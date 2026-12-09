"""Allowlisted public source tools and state-only files for the Deep Agents harness."""
import hashlib
import json
import posixpath
import time

from deepagents.backends import StateBackend
from deepagents.middleware.filesystem import FilesystemMiddleware
from deepagents.backends.utils import create_file_data, file_data_to_string
from langchain.agents.middleware import AgentMiddleware
from langchain.tools import ToolRuntime
from langchain_core.messages import ToolMessage
from langchain_core.tools import StructuredTool
from langgraph.types import Command

from app.agent import loop
from app.agent.deep_state import public_bytes, public_state, STATE_LIMIT
from app.agent.tools import TOOL_SCHEMAS, Tools
from app.agent.validation import evidence_index
from app.errors import AnalysisError
from app.lawapi import LawApiError
from app.rag.base import RetrieverError
from app.schemas import Evidence


class NotesBackend(StateBackend):
    def __init__(self, writable=True):
        super().__init__()
        self.writable = writable

    def _path(self, path, write=False):
        if not isinstance(path, str) or '\\' in path or '\x00' in path or '..' in path.split('/'):
            raise AnalysisError('UNSAFE_SOURCE_DATA', 409)
        normalized = posixpath.normpath(path)
        allowed = normalized in ('/', '/evidence', '/notes') or normalized.startswith(('/evidence/', '/notes/'))
        if not allowed or (write and (not self.writable or not normalized.startswith('/notes/'))):
            raise AnalysisError('UNSAFE_SOURCE_DATA', 409)
        return normalized

    def read(self, file_path, offset=0, limit=2000):
        return super().read(self._path(file_path), offset, min(limit, 2000))

    def ls(self, path):
        return super().ls(self._path(path))

    def write(self, file_path, content):
        self._path(file_path, True)
        public_state(content)
        if len(content.encode()) > STATE_LIMIT:
            raise AnalysisError('CONTEXT_BUDGET_EXCEEDED')
        return super().write(file_path, content)

    def edit(self, file_path, old_string, new_string, replace_all=False):
        self._path(file_path, True)
        public_state([old_string,new_string])
        existing = self._read_files().get(file_path)
        if existing is not None:
            text = file_data_to_string(existing)
            count = text.count(old_string) if replace_all else min(1, text.count(old_string))
            projected = len(text.encode()) + count * (len(new_string.encode()) - len(old_string.encode()))
            if projected > STATE_LIMIT:
                raise AnalysisError('CONTEXT_BUDGET_EXCEEDED')
        return super().edit(file_path,old_string,new_string,replace_all)

    def _send_files_update(self, update):
        if len(public_bytes({**self._read_files(), **update})) > STATE_LIMIT:
            raise AnalysisError('CONTEXT_BUDGET_EXCEEDED')
        super()._send_files_update(update)


def file_middleware(backend, writable):
    # Disable implicit tool/human-message offload: these writes bypass the explicit file-tool budget.
    return FilesystemMiddleware(backend=backend, tools=['ls','read_file',*(['write_file','edit_file'] if writable else [])], tool_token_limit_before_evict=None, human_message_token_limit_before_evict=None)


def submission_tool():
    """End only the research harness; the outer graph still verifies every candidate."""
    async def submit(runtime: ToolRuntime, **kwargs):
        value = loop._Final.model_validate(kwargs).model_dump(mode='json')
        public_state(value)
        return Command(update={'submitted':value, 'messages':[ToolMessage('초안 후보 제출',name='JSON',tool_call_id=runtime.tool_call_id)]})
    return StructuredTool.from_function(
        name='JSON', description='조사가 끝나면 memo와 open_questions로 최종 초안 후보를 제출합니다. 제출 후 별도 원문 검증을 수행하며 업무 저장이나 승인을 실행하지 않습니다.',
        args_schema=loop._Final.model_json_schema(), coroutine=submit, return_direct=True,
    )


def evidence_files(records):
    return {'/evidence/'+hashlib.sha256(e.id.encode()).hexdigest()[:24]+'.txt': create_file_data(e.id+'\n'+e.title+'\n'+e.body) for e in records}


def merge_evidence(left, right):
    public_state([left,right])
    return [e.model_dump(mode='json') for e in evidence_index([Evidence.model_validate(x) for x in [*left,*right]]).values()]


def merge_calls(left, right):
    merged = {}
    for item in [*left,*right]:
        key=item.get('call_id') or f"old-{item['seq']}"
        if key in merged and merged[key] != item:
            # seq is assigned when a child history merges back into its parent.
            if {k:v for k,v in merged[key].items() if k!='seq'} != {k:v for k,v in item.items() if k!='seq'}:
                raise AnalysisError('INVALID_MODEL_OUTPUT')
        merged[key]=item
    return [{**value,'seq':i+1} for i,value in enumerate(merged.values())]


def business_call_id(runtime, call_id):
    namespace = runtime.config.get('configurable', {}).get('checkpoint_ns', '')
    return hashlib.sha256(namespace.encode()).hexdigest()[:24] + ':' + call_id


class BoundedTools(AgentMiddleware):
    def __init__(self, budget, deadline):
        self.budget,self.deadline=budget,deadline

    async def awrap_tool_call(self, request, handler):
        if time.monotonic() >= self.deadline:
            raise AnalysisError('ANALYSIS_SLICE_EXHAUSTED')
        public_state(request.tool_call)
        if request.tool is None:
            raise AnalysisError('UNKNOWN_TOOL')
        await self.budget.reserve('tools')
        result=await handler(request)
        if isinstance(result, ToolMessage):
            if result.status=='error':
                raise AnalysisError('INVALID_MODEL_OUTPUT')
            result=Command(update={'messages':[result]})
        if not isinstance(result, Command) or not isinstance(result.update,dict):
            raise AnalysisError('INVALID_MODEL_OUTPUT')
        public_state(result.update)
        updates=dict(result.update)
        call=request.tool_call
        if call['name'] not in {x['function']['name'] for x in TOOL_SCHEMAS}:
            # Do not copy generated prose or raw task prompts into business tool summaries.
            record={'call_id':business_call_id(request.runtime, call['id']),'seq':1,'tool':call['name'],'args':{},'result_summary':'작업 완료','evidence_ids':[]}
            updates['calls']=[*updates.get('calls',[]),record]
        return Command(update=updates, goto=result.goto, resume=result.resume, graph=result.graph)


def source_tools(req, budget):
    impl=Tools(loop.get_law_api(),loop.get_retriever(),req.group_code,req.interest_text,req.law.mst,req.law.law_id)
    async def reserve_http():
        await budget.reserve('http')
    impl.api.before_request=reserve_http
    tools=[]
    for schema in TOOL_SCHEMAS:
        spec=schema['function']
        def make(name):
            async def run(runtime: ToolRuntime, **kwargs):
                try:
                    found=await impl.run(name,kwargs)
                    ids,summary=impl.outcome(found)
                except (LawApiError,RetrieverError,ValueError) as error:
                    found,ids,summary=[],[],f'오류: {type(error).__name__}'
                data=[e.model_dump(mode='json') for e in found]
                public_state(data)
                try:
                    evidence_index([*req.evidence,*(Evidence.model_validate(x) for x in runtime.state.get('acquired',[])),*found],law=req.law)
                except ValueError as error:
                    if str(error) == 'EVIDENCE_CONFLICT':
                        raise AnalysisError('EVIDENCE_CONFLICT') from None
                    raise
                record={'call_id':business_call_id(runtime, runtime.tool_call_id),'seq':1,'tool':name,'args':kwargs,'result_summary':summary,'evidence_ids':ids}
                return Command(update={'acquired':data,'calls':[record],'files':evidence_files(found),'messages':[ToolMessage(json.dumps(data,ensure_ascii=False),tool_call_id=runtime.tool_call_id)]})
            return run
        tools.append(StructuredTool.from_function(name=spec['name'],description=spec['description'],args_schema=spec['parameters'],coroutine=make(spec['name'])))
    return tools
