"""Only public analysis values may cross the durable storage boundary."""

import os
import re
from collections.abc import Mapping
from urllib.parse import unquote

from psycopg import ProgrammingError
from psycopg.conninfo import conninfo_to_dict

from app.errors import AnalysisError


_SECRET_ENV = ("AI_TOKEN", "NVIDIA_API_KEY", "GROQ_API_KEY", "CLOUDFLARE_API_TOKEN", "LAW_OC")
_CREDENTIAL_NAME = (
    r"(?:oc|law[_-]?oc|service[_-]?key|(?:x[_-]?)?api[_-]?key|(?:nvidia|groq)[_-]?api[_-]?key|"
    r"(?:access[_-]?|refresh[_-]?|(?:x[_-]?)?ai[_-]?|cloudflare[_-]?api[_-]?)?token|"
    r"(?:proxy[_-]?)?authorization|password|client[_-]?secret|cookie|set[_-]?cookie|agent[_-]?checkpoint[_-]?dsn)"
)
_PRIVATE_FIELD = re.compile(_CREDENTIAL_NAME, re.I)
_PRIVATE_TEXT = re.compile(
    rf"[?&]{_CREDENTIAL_NAME}=|[\"']{_CREDENTIAL_NAME}[\"']\s*:|https?://[^\s/]+:[^\s/]+@|"
    r"authorization\s*:\s*(?:basic|bearer)\s+\S",
    re.I,
)


def _configured_values():
    values = [os.environ.get(key, "").strip() for key in _SECRET_ENV]
    dsn = os.environ.get("AGENT_CHECKPOINT_DSN")
    if dsn:
        try:
            values.append(conninfo_to_dict(dsn).get("password", ""))
        except ProgrammingError:
            pass
    return [value for value in values if value]


def unsafe_data(value):
    configured = _configured_values()

    def private(item):
        if isinstance(item, Mapping):
            return any(
                not isinstance(key, str) or _PRIVATE_FIELD.fullmatch(unquote(key)) or private(key) or private(val)
                for key, val in item.items()
            )
        if isinstance(item, (list, tuple)):
            return any(private(val) for val in item)
        if isinstance(item, str):
            decoded = unquote(item)
            return bool(_PRIVATE_TEXT.search(decoded)) or any(
                secret in item or secret in decoded for secret in configured
            )
        return item is not None and not isinstance(item, (bool, int, float))

    return private(value)


def require_public(value):
    if unsafe_data(value):
        raise AnalysisError("UNSAFE_SOURCE_DATA", 409)
