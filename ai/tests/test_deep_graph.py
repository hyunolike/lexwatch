import time
import pytest
from langgraph.checkpoint.memory import InMemorySaver
from app.agent.graph import initial_state, response
from test_agent import Scripted, final, req, tc, law_api
from test_agent_graph import Budget, article, checks


async def invoke(r,llm):
    from app.agent.deep_graph import build_deep_graph
    b=Budget();g=build_deep_graph(r,llm,b,time.monotonic()+20,InMemorySaver())
    state=await g.ainvoke(initial_state(),{'configurable':{'thread_id':'deep'},'recursion_limit':100},durability='sync')
    return response(r,state,llm.info,False,'deepagents-v1',[]),b,state


async def test_real_harness_candidate_uses_common_verification():
    e=article();result,b,state=await invoke(req([e]),Scripted(final([e.id]),checks('supported',e.body)))
    assert result.status=='ok' and result.memo[0].citations==[e.id]
    assert b.counts['models']==2 and state['messages']


async def test_plan_and_readonly_tool_history_survive_harness(monkeypatch):
    from app.agent import loop
    monkeypatch.setattr(loop,'get_law_api',law_api)
    e=article()
    llm=Scripted(tc('write_todos',todos=[{'content':'원문 확인','status':'in_progress'}]),tc('get_article',law_id='001872',article_no='50'),final([e.id]),checks('supported','1주 간의 근로시간은 휴게시간을 제외하고 40시간을 초과할 수 없다.'))
    result,b,state=await invoke(req(),llm)
    assert [c.tool for c in result.tool_calls]==['write_todos','get_article']
    assert result.status=='ok'
    assert result.new_evidence and state['todos'][0]['content']=='원문 확인'
    assert b.counts['tools']==2 and b.counts['http']==1


async def test_researcher_returns_actual_evidence_not_just_prose(monkeypatch):
    from app.agent import loop
    monkeypatch.setattr(loop,'get_law_api',law_api)
    e=article()
    llm=Scripted(tc('task',description='근로시간 원문을 조회하라',subagent_type='source-researcher'),tc('get_article',law_id='001872',article_no='50'),{'result':'원문 확인'},final([e.id]),checks('supported','1주 간의 근로시간은 휴게시간을 제외하고 40시간을 초과할 수 없다.'))
    result,b,state=await invoke(req(),llm)
    assert result.status=='ok'
    assert result.new_evidence and result.new_evidence[0].content_level=='source_text'
    assert {c.tool for c in result.tool_calls}=={'task','get_article'}
    assert b.counts['models']==5 and b.counts['tools']==2 and b.counts['http']==1


async def test_notes_can_be_written_but_cannot_create_citation_evidence():
    e=article()
    result,b,state=await invoke(req([e]),Scripted(tc('write_file',file_path='/notes/check.txt',content='메모는 법률 원문이 아니다.'),final([e.id]),checks('supported',e.body)))
    assert result.status=='ok' and not result.new_evidence
    assert state['files']['/notes/check.txt']['content']=='메모는 법률 원문이 아니다.'
    assert b.counts['tools']==1


@pytest.mark.parametrize('path',['/evidence/fake.txt','/etc/passwd','/notes/../evidence/fake.txt'])
async def test_harness_cannot_overwrite_sources_or_read_host_files(path):
    from app.errors import AnalysisError
    with pytest.raises(AnalysisError,match='UNSAFE_SOURCE_DATA|INVALID_MODEL_OUTPUT'):
        await invoke(req(),Scripted(tc('write_file',file_path=path,content='위조 원문')))


async def test_multi_tool_batch_is_rejected_before_any_tool_runs():
    from app.providers.llm.base import LLMResponse
    from app.errors import AnalysisError
    from app.agent.deep_graph import build_deep_graph
    class Parallel(Scripted):
        async def chat(self,*args,**kwargs):
            return LLMResponse(content=None,provider=self.info,tool_calls=[tc('task',description='A',subagent_type='source-researcher'),tc('task',description='B',subagent_type='source-researcher'),tc('write_file',file_path='/notes/x',content='x')])
    b=Budget();llm=Parallel();g=build_deep_graph(req(),llm,b,time.monotonic()+10,InMemorySaver())
    with pytest.raises(AnalysisError,match='INVALID_MODEL_OUTPUT'):
        await g.ainvoke(initial_state(),{'configurable':{'thread_id':'multi'}})
    assert b.counts=={'models':1}


from test_agent_persistence import store, identified

async def test_real_postgres_harness_saves_tool_routes_and_full_message_state(store,monkeypatch):
    from app.agent.deep_graph import build_deep_graph
    from app.agent import loop
    monkeypatch.setattr(loop,'get_law_api',law_api)
    r=identified();e=article()
    async with store.owner(r.analysis_id,r.input_fingerprint,'deepagents-v1') as owner:
        g=build_deep_graph(r,Scripted(tc('get_article',law_id='001872',article_no='50'),final([e.id]),checks('supported','1주 간의 근로시간은 휴게시간을 제외하고 40시간을 초과할 수 없다.')),owner,time.monotonic()+20,owner.saver)
        cfg={'configurable':{'thread_id':owner.thread_id},'recursion_limit':100}
        state=await g.ainvoke(initial_state(),cfg,durability='sync')
        assert state['reason']=='SUPPORTED' and len(state['acquired'])==1
        assert (await owner.snapshot())['tools']==1


async def test_native_json_submission_ends_harness_but_runs_common_verification():
    e=article()
    payload=final([e.id])
    result,b,state=await invoke(req([e]),Scripted(tc('JSON',**payload),checks('supported',e.body)))
    assert result.status=='ok' and result.memo[0].citations==[e.id]
    assert b.counts['models']==2 and b.counts['tools']==1
    assert state['submitted']==payload and [c.tool for c in result.tool_calls]==['JSON']


async def test_native_submission_cannot_bypass_invalid_citation_check():
    e=article()
    result,b,state=await invoke(req([e]),Scripted(tc('JSON',**final(['missing-source'])),{'memo':[],'open_questions':['확인 필요']}))
    assert result.status=='insufficient_evidence' and not result.memo
    assert b.counts['models']==2 and b.counts['tools']==1


async def test_groq_wire_declares_json_submission_schema(store):
    import httpx,json
    from app.providers.llm.nim import GroqProvider
    e=article();sent=[]
    def handle(request):
        body=json.loads(request.content);sent.append(body)
        if len(sent)==1:
            names={t['function']['name'] for t in body.get('tools',[])}
            if 'JSON' not in names:
                return httpx.Response(400,json={'error':{'code':'tool_use_failed','message':"attempted to call tool 'JSON' which was not in request.tools"}})
            message={'content':None,'tool_calls':[{'id':'native-final','type':'function','function':{'name':'JSON','arguments':json.dumps(final([e.id]))}}]}
        else:
            assert 'tools' not in body and body['response_format']['json_schema']['name']=='support_checks'
            message={'content':json.dumps(checks('supported',e.body))}
        return httpx.Response(200,json={'choices':[{'message':message}]})
    provider=GroqProvider('test',max_retries=0,transport=httpx.MockTransport(handle))
    from app.agent.deep_graph import build_deep_graph
    r=identified([e])
    async with store.owner(r.analysis_id,r.input_fingerprint,'deepagents-v1') as owner:
        g=build_deep_graph(r,provider,owner,time.monotonic()+20,owner.saver)
        state=await g.ainvoke(initial_state(),{'configurable':{'thread_id':owner.thread_id},'recursion_limit':100},durability='sync')
        result=response(r,state,provider.info,False,'deepagents-v1',[])
        counts=await owner.snapshot()
    assert result.status=='ok' and len(sent)==2
    assert (counts['models'],counts['providers'],counts['tools'])==(2,2,1)


async def test_researcher_cannot_submit_a_final_draft():
    from app.errors import AnalysisError
    with pytest.raises(AnalysisError,match='UNKNOWN_TOOL'):
        await invoke(req(),Scripted(tc('task',description='원문 조사',subagent_type='source-researcher'),tc('JSON',memo=[],open_questions=[])))
