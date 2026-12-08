import pytest
from app.agent.loop import analyze
from app.errors import AnalysisError
from test_agent import Scripted, req
from test_agent_persistence import identified
from app.providers.llm.mock import MockLLMProvider


async def test_deep_mode_requires_identity_before_any_call(monkeypatch):
    monkeypatch.setenv('AGENT_RUNTIME','deepagents')
    with pytest.raises(AnalysisError,match='ANALYSIS_ID_REQUIRED'):
        await analyze(req(),Scripted())


async def test_deep_mode_requires_storage_and_does_not_silently_run_legacy(monkeypatch):
    from app.agent import runtime
    monkeypatch.setenv('AGENT_RUNTIME','deepagents');monkeypatch.setattr(runtime,'store',None)
    with pytest.raises(AnalysisError,match='ANALYSIS_STORAGE'):
        await analyze(identified(),Scripted())


async def test_deep_keyless_is_explicit_fallback(monkeypatch):
    monkeypatch.setenv('AGENT_RUNTIME','deepagents')
    result=await analyze(req(),MockLLMProvider())
    assert result.provider.name=='extract-fallback' and result.analysis is None


def test_contract_can_identify_deepagents_without_changing_old_values():
    from app.agent.models import AnalysisInfo
    for name in ['langgraph','deepagents']:
        assert AnalysisInfo(runtime=name,graph_version='test',resumed=False,termination_reason='SUPPORTED',checks=[],usage=[]).runtime==name
