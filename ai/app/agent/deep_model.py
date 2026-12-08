"""LangChain model interface over the existing budgeted provider port."""
import json
import time
from typing import Any

from langchain_core.language_models.chat_models import BaseChatModel
from langchain_core.messages import AIMessage, HumanMessage, SystemMessage, ToolMessage
from langchain_core.outputs import ChatGeneration, ChatResult
from langchain_core.utils.function_calling import convert_to_openai_tool
from pydantic import Field

from app.agent.deep_state import public_state
from app.agent.hooks import observe_attempts
from app.agent.privacy import require_public
from app.errors import AnalysisError
from app.providers.llm.base import OutputInvalid


class ProviderChatModel(BaseChatModel):
    provider: Any = Field(exclude=True)
    budget: Any = Field(exclude=True)
    deadline: float
    node: str = 'deepagents'
    model_name: str = 'lexwatch:bounded'
    profile: dict = Field(default_factory=lambda: {'max_input_tokens': 32768, 'tool_calling': True})

    @property
    def _llm_type(self):
        return 'lexwatch'

    @property
    def _identifying_params(self):
        return {'model_name': self.model_name}

    def get_num_tokens_from_messages(self, messages, tools=None):
        # Local conservative estimate; no tokenizer/model downloads or hidden API calls.
        return sum(len(str(m.content)) + 32 for m in messages) + (len(str(tools)) if tools else 0)

    def bind_tools(self, tools, **kwargs):
        return self.bind(tools=[convert_to_openai_tool(t) for t in tools])

    def _generate(self, messages, stop=None, run_manager=None, **kwargs):
        raise NotImplementedError('use async provider calls')

    async def _agenerate(self, messages, stop=None, run_manager=None, **kwargs):
        public_state(messages)
        wire = []
        for message in messages:
            content = message.content
            if not isinstance(content, str):
                if not all(isinstance(b, dict) and b.get('type') == 'text' and isinstance(b.get('text'), str) for b in content):
                    raise AnalysisError('UNSAFE_SOURCE_DATA', 409)
                content = '\n'.join(b['text'] for b in content)
            if isinstance(message, SystemMessage):
                item = {'role': 'system', 'content': content}
            elif isinstance(message, HumanMessage):
                item = {'role': 'user', 'content': content}
            elif isinstance(message, ToolMessage):
                item = {'role': 'tool', 'content': content, 'tool_call_id': message.tool_call_id}
            elif isinstance(message, AIMessage):
                if message.invalid_tool_calls:
                    raise AnalysisError('INVALID_MODEL_OUTPUT')
                item = {'role': 'assistant', 'content': content}
                if message.tool_calls:
                    item['tool_calls'] = [{'id': c['id'], 'type': 'function', 'function': {'name': c['name'], 'arguments': json.dumps(c['args'], ensure_ascii=False)}} for c in message.tool_calls]
            else:
                raise AnalysisError('UNSAFE_SOURCE_DATA', 409)
            wire.append(item)
        require_public(wire)
        if time.monotonic() >= self.deadline:
            raise AnalysisError('ANALYSIS_SLICE_EXHAUSTED')
        await self.budget.reserve('models')
        try:
            with observe_attempts(self.budget, self.node):
                reply = await self.provider.chat(wire, tools=kwargs.get('tools'), response_format=kwargs.get('response_format'), deadline=self.deadline)
        except OutputInvalid:
            raise AnalysisError('INVALID_MODEL_OUTPUT') from None
        if len(reply.tool_calls) > 1:
            # Reject the complete batch; never silently drop calls or fan out a task alongside another tool.
            raise AnalysisError('INVALID_MODEL_OUTPUT')
        previous = {c['id'] for m in messages if isinstance(m, AIMessage) for c in m.tool_calls}
        calls = []
        for call in reply.tool_calls:
            if type(call.arguments) is not dict or type(call.id) is not str or not call.id or type(call.name) is not str:
                raise AnalysisError('INVALID_MODEL_OUTPUT')
            call_id = call.id
            if call_id in previous:
                call_id = f'{call_id}_{len(messages)}'
            calls.append({'name': call.name, 'args': call.arguments, 'id': call_id, 'type': 'tool_call'})
        answer = AIMessage(content=reply.content or '', tool_calls=calls, response_metadata={'provider': reply.provider.model_dump(mode='json')})
        public_state(answer)
        return ChatResult(generations=[ChatGeneration(message=answer)])
