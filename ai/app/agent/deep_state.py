"""Closed, public JSON checkpoint format; never import constructors from stored data."""
import json
import math

from langchain_core.messages import AIMessage, HumanMessage, SystemMessage, ToolMessage, RemoveMessage
from langgraph.types import Send

from app.agent.privacy import require_public
from app.errors import AnalysisError

_MESSAGES = {c.__name__: c for c in (AIMessage, HumanMessage, SystemMessage, ToolMessage, RemoveMessage)}
STATE_LIMIT = 1024 * 1024


def _pack(value):
    if value is None or type(value) in (str, bool, int):
        return value
    if type(value) is float and math.isfinite(value):
        return value
    if type(value) is dict:
        if any(type(k) is not str for k in value):
            raise AnalysisError('UNSAFE_SOURCE_DATA', 409)
        return {'t': 'dict', 'v': {k: _pack(v) for k, v in value.items()}}
    if type(value) in (list, tuple):
        return {'t': 'tuple' if type(value) is tuple else 'list', 'v': [_pack(v) for v in value]}
    if type(value).__name__ in _MESSAGES and type(value) is _MESSAGES[type(value).__name__]:
        return {'t': 'message', 'k': type(value).__name__, 'v': _pack(value.model_dump(mode='json'))}
    if type(value) is Send:
        return {'t': 'send', 'node': value.node, 'arg': _pack(value.arg)}
    raise AnalysisError('UNSAFE_SOURCE_DATA', 409)


def _unpack(value):
    if value is None or type(value) in (str, bool, int):
        return value
    if type(value) is float and math.isfinite(value):
        return value
    if type(value) is not dict or type(value.get('t')) is not str:
        raise ValueError('invalid public checkpoint envelope')
    kind = value['t']
    if kind == 'dict' and set(value) == {'t','v'} and type(value['v']) is dict:
        return {k: _unpack(v) for k, v in value['v'].items()}
    if kind in ('list', 'tuple') and set(value) == {'t','v'} and type(value['v']) is list:
        result = [_unpack(v) for v in value['v']]
        return tuple(result) if kind == 'tuple' else result
    if kind == 'message' and set(value) == {'t','k','v'} and type(value['k']) is str and value['k'] in _MESSAGES:
        body = _unpack(value['v'])
        if type(body) is not dict:
            raise ValueError('invalid message body')
        return _MESSAGES[value['k']](**body)
    if kind == 'send' and set(value) == {'t','node','arg'} and type(value['node']) is str:
        return Send(value['node'], _unpack(value['arg']))
    raise ValueError('unknown public checkpoint type')


def public_state(value):
    packed = _pack(value)
    require_public(packed)
    return packed


def public_bytes(value):
    return json.dumps(public_state(value), ensure_ascii=False, separators=(',', ':'), allow_nan=False).encode()


class PublicSerializer:
    def dumps_typed(self, obj):
        blob = public_bytes(obj)
        if len(blob) > STATE_LIMIT:
            raise AnalysisError('CONTEXT_BUDGET_EXCEEDED')
        return 'lexwatch-json-v1', blob

    def loads_typed(self, data):
        kind, blob = data
        if kind != 'lexwatch-json-v1' or len(blob) > STATE_LIMIT:
            raise AnalysisError('UNSAFE_SOURCE_DATA', 409)
        try:
            packed = json.loads(blob)
            require_public(packed)
            return _unpack(packed)
        except (KeyError, TypeError, ValueError, RecursionError):
            raise AnalysisError('UNSAFE_SOURCE_DATA', 409) from None
