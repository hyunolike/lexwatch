"""The checkpoint boundary rejects secret/unknown values and restores control types."""
import pytest
from langchain_core.messages import AIMessage, HumanMessage, ToolMessage, RemoveMessage
from langgraph.types import Send
from app.errors import AnalysisError


def test_public_codec_round_trips_messages_and_send_without_tag_injection():
    from app.agent.deep_state import PublicSerializer
    value = {'messages': [HumanMessage('질문', id='h'), AIMessage('', id='a', tool_calls=[{'name':'read_file','args':{'file_path':'/evidence/x'},'id':'c','type':'tool_call'}]), ToolMessage('원문', tool_call_id='c'), RemoveMessage(id='h')], 'next': Send('tools', {'x': 1}), 'user': {'t': 'message', 'v': {'secret': 'ordinary'}}}
    serde = PublicSerializer()
    restored = serde.loads_typed(serde.dumps_typed(value))
    assert restored['messages'][1].tool_calls[0]['id'] == 'c'
    assert restored['messages'][2].tool_call_id == 'c'
    assert restored['messages'][3].id == 'h'
    assert restored['next'].node == 'tools' and restored['next'].arg == {'x': 1}
    assert restored['user'] == value['user']


@pytest.mark.parametrize('value', [object(), {'authorization': 'Bearer hidden'}, AIMessage('https://example.com/?OC=private')])
def test_public_codec_rejects_uninspectable_or_credentialed_state(value):
    from app.agent.deep_state import PublicSerializer
    with pytest.raises(AnalysisError, match='UNSAFE_SOURCE_DATA'):
        PublicSerializer().dumps_typed(value)


def test_public_codec_checks_secrets_inside_tool_arguments(monkeypatch):
    from app.agent.deep_state import PublicSerializer
    monkeypatch.setenv('AI_TOKEN', 'not-for-durable-storage')
    m = AIMessage('', tool_calls=[{'name':'write_file','args':{'content':'not-for-durable-storage'},'id':'c','type':'tool_call'}])
    with pytest.raises(AnalysisError, match='UNSAFE_SOURCE_DATA'):
        PublicSerializer().dumps_typed(m)


from test_agent_persistence import store, identified

async def test_guarded_postgres_round_trip_and_aggregate_namespace_bound(store):
    from langgraph.checkpoint.base import empty_checkpoint
    r=identified()
    async with store.owner(r.analysis_id,r.input_fingerprint,'deepagents-v1') as owner:
        for ns in ['parent','child']:
            c=empty_checkpoint(); c['channel_values']={'messages':[HumanMessage('가'*120000)]};c['channel_versions']={'messages':'1'}
            cfg={'configurable':{'thread_id':owner.thread_id,'checkpoint_ns':ns}}
            saved=await owner.saver.aput(cfg,c,{}, {'messages':'1'})
            result=await owner.saver.aget_tuple(saved)
            assert result.checkpoint['channel_values']['messages'][0].content=='가'*120000
        c=empty_checkpoint();c['channel_values']={'messages':[HumanMessage('나'*120000)]};c['channel_versions']={'messages':'1'}
        with pytest.raises(AnalysisError,match='CONTEXT_BUDGET_EXCEEDED'):
            await owner.saver.aput({'configurable':{'thread_id':owner.thread_id,'checkpoint_ns':'third'}},c,{}, {'messages':'1'})


@pytest.mark.parametrize('blob',[b'[]',b'NaN',b'{"t":"dict","v":[]}',b'{"t":"message","k":[],"v":{}}'])
def test_decoder_rejects_malformed_envelopes_without_leaking_type_errors(blob):
    from app.agent.deep_state import PublicSerializer
    with pytest.raises(AnalysisError,match='UNSAFE_SOURCE_DATA'):
        PublicSerializer().loads_typed(('lexwatch-json-v1',blob))


async def test_pending_child_writes_are_public_and_share_atomic_state_limit(store, monkeypatch):
    import asyncio
    from langgraph.checkpoint.base import empty_checkpoint
    monkeypatch.setenv('AI_TOKEN', 'deep-pending-secret-sentinel')
    r=identified()
    async with store.owner(r.analysis_id,r.input_fingerprint,'deepagents-v1') as owner:
        configs=[]
        for ns in ('parent','child'):
            c=empty_checkpoint();c['channel_values']={'messages':[HumanMessage('public')]};c['channel_versions']={'messages':'1'}
            configs.append(await owner.saver.aput({'configurable':{'thread_id':owner.thread_id,'checkpoint_ns':ns}},c,{}, {'messages':'1'}))
        with pytest.raises(AnalysisError,match='UNSAFE_SOURCE_DATA'):
            await owner.saver.aput_writes(configs[1],[('messages',ToolMessage('deep-pending-secret-sentinel',tool_call_id='child'))],'unsafe')
        outcomes=await asyncio.gather(*(owner.saver.aput_writes(cfg,[('messages',HumanMessage('가'*190000))],f'task-{i}') for i,cfg in enumerate(configs)),return_exceptions=True)
        assert sum(outcome is None for outcome in outcomes)==1
        assert sum(isinstance(outcome,AnalysisError) and outcome.code=='CONTEXT_BUDGET_EXCEEDED' for outcome in outcomes)==1
        for cfg in configs:
            restored=await owner.saver.aget_tuple(cfg)
            assert 'deep-pending-secret-sentinel' not in str(restored)


async def test_deep_namespace_switches_preserve_budget_and_clear_destination(store):
    from langgraph.checkpoint.base import empty_checkpoint
    r=identified()
    for version in ('deepagents-v1','v1','deepagents-v1'):
        async with store.owner(r.analysis_id,r.input_fingerprint,version) as owner:
            cfg={'configurable':{'thread_id':owner.thread_id,'checkpoint_ns':''}}
            assert await owner.saver.aget_tuple(cfg) is None
            await owner.reserve('models')
            c=empty_checkpoint();c['channel_values']={'x':'saved'};c['channel_versions']={'x':'1'}
            await owner.saver.aput(cfg,c,{}, {'x':'1'})
            count=(await owner.snapshot())['models']
    assert count==3
