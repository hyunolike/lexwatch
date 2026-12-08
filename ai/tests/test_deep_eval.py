import os
from copy import deepcopy
import pytest
from test_agent_eval import evaluator, ROOT


async def test_durable_evaluator_runs_harness_and_does_not_use_expected_as_provider_answer():
    if not os.getenv('AGENT_TEST_DSN'):pytest.skip('dedicated test DB required')
    m=evaluator();case=deepcopy(m.load_cases(ROOT/'eval/agent_cases.jsonl')[0])
    case['expected']['status']='insufficient_evidence'
    [row]=await m.run_cases([case],agent_runtime='deepagents')
    assert row['result']['analysis']['runtime']=='deepagents'
    assert row['result']['status']=='ok' and not row['passed']
