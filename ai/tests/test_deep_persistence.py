"""Deep Agents recovery uses real PostgreSQL and shared process-independent budgets."""
import pytest
from test_agent import Scripted, final, tc, law_api
from test_agent_graph import checks, article
from test_agent_persistence import store, identified
from app.agent.loop import analyze
from app.providers.llm.base import LLMError
from app.errors import AnalysisError


async def test_delegated_research_resumes_child_checkpoint_and_replays_completed_result(store,monkeypatch):
    from app.agent import loop
    monkeypatch.setenv('AGENT_RUNTIME','deepagents')
    monkeypatch.setattr(loop,'get_law_api',law_api)
    r=identified();e=article()
    first=Scripted(tc('task',description='원문 확인',subagent_type='source-researcher'),tc('get_article',law_id='001872',article_no='50'),LLMError('private payload',code='LLM_UPSTREAM'))
    with pytest.raises(AnalysisError,match='ANALYSIS_UPSTREAM'):
        await analyze(r,first)
    def api():
        impl=law_api()
        async def forbidden(*args,**kwargs):
            raise AssertionError('saved researcher tool was repeated')
        impl.law_articles=forbidden
        return impl
    monkeypatch.setattr(loop,'get_law_api',api)
    result=await analyze(r,Scripted({'result':'원문 확인'},final([e.id]),checks('supported','1주 간의 근로시간은 휴게시간을 제외하고 40시간을 초과할 수 없다.')))
    assert result.status=='ok' and result.analysis.runtime=='deepagents' and result.analysis.resumed
    assert len(result.new_evidence)==1 and {c.tool for c in result.tool_calls}=={'task','get_article'}
    assert await analyze(r,Scripted())==result
    async with store.owner(r.analysis_id,r.input_fingerprint,'deepagents-v1') as owner:
        row=await owner.snapshot()
        # The unfinished parent task is entered again; its child source tool is not.
        assert (row['models'],row['tools'],row['http'])==(6,3,1)
        assert 'private payload' not in str(row)


async def test_harness_budget_is_terminal_hold_not_a_hidden_sdk_retry(store,monkeypatch):
    monkeypatch.setenv('AGENT_RUNTIME','deepagents')
    r=identified()
    async with store.owner(r.analysis_id,r.input_fingerprint,'deepagents-v1') as owner:
        for _ in range(6):await owner.reserve('models')
        await owner.finish(None,0)
    result=await analyze(r,Scripted())
    assert result.status=='insufficient_evidence' and result.analysis.termination_reason=='MODELS_BUDGET_EXHAUSTED'
    assert not result.memo


async def test_killed_researcher_process_resumes_in_a_fresh_process(store,monkeypatch):
    import asyncio,json,os,sys
    monkeypatch.setenv('AGENT_RUNTIME','deepagents')
    code=r'''
import asyncio,json,sys
sys.path.insert(0,'tests')
from test_agent import Scripted,tc,final,law_api
from test_agent_graph import checks,article
from app.agent import runtime,loop
from app.agent.loop import AnalyzeRequest,analyze
class Child(Scripted):
    async def chat(self,*args,**kwargs):
        if sys.argv[1]=='first' and self.calls==2:
            print('child source checkpoint saved',flush=True)
            await asyncio.Event().wait()
        return await super().chat(*args,**kwargs)
async def main():
    def api():
        value=law_api()
        if sys.argv[1]=='resume':
            async def forbidden(*args,**kwargs):
                raise AssertionError('saved source repeated after process kill')
            value.law_articles=forbidden
        return value
    loop.get_law_api=api
    r=AnalyzeRequest.model_validate_json(sys.argv[2])
    e=article()
    llm=Child(tc('task',description='원문 확인',subagent_type='source-researcher'),tc('get_article',law_id='001872',article_no='50')) if sys.argv[1]=='first' else Child({'result':'원문 확인'},final([e.id]),checks('supported','1주 간의 근로시간은 휴게시간을 제외하고 40시간을 초과할 수 없다.'))
    async with runtime.lifespan(None):
        result=await analyze(r,llm)
    print(result.model_dump_json(),flush=True)
asyncio.run(main())
'''
    r=identified();payload=r.model_dump_json()
    first=await asyncio.create_subprocess_exec(sys.executable,'-c',code,'first',payload,stdout=asyncio.subprocess.PIPE,stderr=asyncio.subprocess.PIPE)
    try:
        marker=await asyncio.wait_for(first.stdout.readline(),20)
        assert marker.strip()==b'child source checkpoint saved'
    finally:
        if first.returncode is None:first.kill()
        await first.communicate()
    resumed=await asyncio.create_subprocess_exec(sys.executable,'-c',code,'resume',payload,stdout=asyncio.subprocess.PIPE,stderr=asyncio.subprocess.PIPE)
    stdout,stderr=await asyncio.wait_for(resumed.communicate(),20)
    assert resumed.returncode==0,stderr.decode()
    result=json.loads(stdout.decode().splitlines()[-1])
    assert result['status']=='ok' and result['analysis']['runtime']=='deepagents' and result['analysis']['resumed']
    assert len(result['new_evidence'])==1
    async with store.owner(r.analysis_id,r.input_fingerprint,'deepagents-v1') as owner:
        row=await owner.snapshot()
        assert (row['http'],row['models'],row['tools'])==(1,6,3)


async def test_provider_ids_can_repeat_between_parent_and_child(store,monkeypatch):
    from app.agent import loop
    monkeypatch.setenv('AGENT_RUNTIME','deepagents');monkeypatch.setattr(loop,'get_law_api',law_api)
    parent=tc('task',description='원문 조사',subagent_type='source-researcher');parent.id='text_call_0'
    child=tc('get_article',law_id='001872',article_no='50');child.id='text_call_0'
    r=identified();e=article()
    result=await analyze(r,Scripted(parent,child,{'result':'확인'},final([e.id]),checks('supported','1주 간의 근로시간은 휴게시간을 제외하고 40시간을 초과할 수 없다.')))
    assert result.status=='ok' and {c.tool for c in result.tool_calls}=={'task','get_article'}


async def test_conflicting_initial_evidence_is_a_terminal_hold(store,monkeypatch):
    monkeypatch.setenv('AGENT_RUNTIME','deepagents')
    e=article();r=identified([e,e.model_copy(update={'source_sha256':'conflicting'})])
    result=await analyze(r,Scripted())
    assert result.status=='insufficient_evidence' and result.analysis.termination_reason=='EVIDENCE_CONFLICT'


async def test_child_source_conflict_is_a_terminal_hold(store,monkeypatch):
    from app.agent import loop
    monkeypatch.setenv('AGENT_RUNTIME','deepagents');monkeypatch.setattr(loop,'get_law_api',law_api)
    e=article().model_copy(update={'source_sha256':'different-original'})
    result=await analyze(identified([e]),Scripted(tc('task',description='원문 조사',subagent_type='source-researcher'),tc('get_article',law_id='001872',article_no='50')))
    assert result.status=='insufficient_evidence' and result.analysis.termination_reason=='EVIDENCE_CONFLICT'
    assert not result.memo


@pytest.mark.parametrize('value',['parse_error','array'])
async def test_bad_native_tool_arguments_become_safe_hold(store,monkeypatch,value):
    from app.providers.llm.base import OutputInvalid,LLMResponse
    monkeypatch.setenv('AGENT_RUNTIME','deepagents')
    class Bad(Scripted):
        async def chat(self,*args,**kwargs):
            if value=='parse_error':raise OutputInvalid('UPSTREAM-SENSITIVE-EXCERPT')
            bad=tc('get_article',law_id='001872');bad.arguments=['invalid']
            return LLMResponse(content=None,provider=self.info,tool_calls=[bad])
    result=await analyze(identified(),Bad())
    assert result.status=='insufficient_evidence' and result.analysis.termination_reason=='INVALID_MODEL_OUTPUT'
    assert 'UPSTREAM-SENSITIVE' not in result.model_dump_json()


async def test_native_submission_respects_exhausted_tool_budget(store,monkeypatch):
    monkeypatch.setenv('AGENT_RUNTIME','deepagents')
    e=article();r=identified([e])
    async with store.owner(r.analysis_id,r.input_fingerprint,'deepagents-v1') as owner:
        for _ in range(8):await owner.reserve('tools')
        await owner.finish(None,0)
    result=await analyze(r,Scripted(tc('JSON',**final([e.id]))))
    assert result.status=='insufficient_evidence' and result.analysis.termination_reason=='TOOLS_BUDGET_EXHAUSTED'
    assert not result.memo


async def test_native_submission_checkpoint_replays_without_new_calls(store,monkeypatch):
    monkeypatch.setenv('AGENT_RUNTIME','deepagents')
    e=article();r=identified([e])
    result=await analyze(r,Scripted(tc('JSON',**final([e.id])),checks('supported',e.body)))
    assert result.status=='ok'
    assert await analyze(r,Scripted())==result
    async with store.owner(r.analysis_id,r.input_fingerprint,'deepagents-v1') as owner:
        counts=await owner.snapshot()
        assert (counts['models'],counts['tools'])==(2,1)


async def test_malformed_native_submission_is_safe_terminal_hold(store,monkeypatch):
    monkeypatch.setenv('AGENT_RUNTIME','deepagents')
    result=await analyze(identified(),Scripted(tc('JSON',memo=['not-a-sentence'],open_questions=[])))
    assert result.status=='insufficient_evidence' and result.analysis.termination_reason=='INVALID_MODEL_OUTPUT'
    assert not result.memo
