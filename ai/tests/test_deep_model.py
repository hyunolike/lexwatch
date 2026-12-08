"""The real model bridge preserves tool protocol and owns every model reservation."""
import time
import pytest
from langchain_core.messages import SystemMessage, HumanMessage, ToolMessage
from test_agent import Scripted, tc
from test_agent_graph import Budget
from app.errors import AnalysisError


async def test_bridge_preserves_tool_round_trip_and_reserves_models():
    from app.agent.deep_model import ProviderChatModel
    llm = Scripted(tc('get_article', law_id='001872', article_no='50'), {'memo': [], 'open_questions': ['확인']})
    b = Budget(); deadline = time.monotonic()+10
    model = ProviderChatModel(provider=llm, budget=b, deadline=deadline)
    bound = model.bind_tools([{'type':'function','function':{'name':'get_article','description':'read','parameters':{'type':'object','properties':{'law_id':{'type':'string'},'article_no':{'type':'string'}}}}}])
    messages = [SystemMessage('원문 확인'), HumanMessage('분석')]
    answer = await bound.ainvoke(messages)
    assert answer.tool_calls[0]['name'] == 'get_article'
    assert answer.tool_calls[0]['id'] == 'cget_article2'
    await bound.ainvoke([*messages,answer,ToolMessage('본문', tool_call_id='cget_article2')])
    assert llm.last_messages[-2]['tool_calls'][0]['function']['name'] == 'get_article'
    assert llm.last_messages[-1] == {'role':'tool','content':'본문','tool_call_id':'cget_article2'}
    assert b.counts['models'] == 2 and llm.deadlines == [deadline,deadline]


async def test_bridge_rejects_unknown_multimodal_content_before_calling_provider():
    from app.agent.deep_model import ProviderChatModel
    b=Budget(); llm=Scripted()
    model=ProviderChatModel(provider=llm,budget=b,deadline=time.monotonic()+10)
    with pytest.raises(AnalysisError, match='UNSAFE_SOURCE_DATA'):
        await model.ainvoke([HumanMessage(content=[{'type':'image_url','image_url':{'url':'file:///etc/passwd'}}])])
    assert llm.calls == 0 and not b.counts
