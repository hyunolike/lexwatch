import pytest
from app.errors import AnalysisError


def test_note_edit_checks_projected_size_before_sdk_replacement(monkeypatch):
    from app.agent import deep_tools
    import deepagents.backends.state as sdk
    backend=deep_tools.NotesBackend()
    monkeypatch.setattr(backend,'_read_files',lambda:{'/notes/x':{'content':'aaaa'}})
    monkeypatch.setattr(deep_tools,'STATE_LIMIT',10)
    def dangerous(*args,**kwargs):
        raise AssertionError('SDK replacement must not allocate an oversize note')
    monkeypatch.setattr(sdk,'perform_string_replacement',dangerous)
    with pytest.raises(AnalysisError,match='CONTEXT_BUDGET_EXCEEDED'):
        backend.edit('/notes/x','a','bbb',replace_all=True)
