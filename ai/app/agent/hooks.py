from contextlib import contextmanager

from app.agent.models import UsageEvent
from app.providers.llm.base import attempt_observer


class _Observer:
    def __init__(self, budget, node):
        self.budget, self.node = budget, node

    async def start(self, provider):
        return await self.budget.reserve(
            "providers",
            UsageEvent(node=self.node, provider=provider, outcome="unknown", resumed=self.budget.resumed),
        )

    async def finish(self, index, outcome, elapsed_ms, usage):
        await self.budget.observe(index, outcome, elapsed_ms, usage)


@contextmanager
def observe_attempts(budget, node):
    token = attempt_observer.set(_Observer(budget, node))
    try:
        yield
    finally:
        attempt_observer.reset(token)
