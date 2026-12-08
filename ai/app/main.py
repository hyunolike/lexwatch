from __future__ import annotations

import asyncio
import logging
import os

from fastapi import FastAPI, Request

from app.agent.loop import AnalyzeRequest, AnalyzeResponse, analyze
from app.agent.runtime import lifespan
from app.auth import TokenAuthMiddleware, configured_token
from app.classify import ClassifyRequest, ClassifyResponse, classify
from app.critique.judge import CritiqueRequest, CritiqueResponse, critique
from app.errors import register_handlers
from app.openapi_compat import install
from app.rag.factory import get_retriever
from app.review_chat import ReviewChatRequest, ReviewChatResponse, review_chat
from app.schemas import EmbedRequest, EmbedResponse
from app.tracing import TraceContextMiddleware, configure_logging

# httpx logs full request URLs (incl. the law API OC) at INFO/DEBUG
for _name in ("httpx", "httpcore"):
    logging.getLogger(_name).setLevel(logging.WARNING)

configure_logging()

# 토큰을 건 배포에서는 문서 경로를 열지 않는다. 계약 생성은 app.openapi()를 직접 부르므로 영향이 없다.
_docs = {} if not configured_token() else {"docs_url": None, "redoc_url": None, "openapi_url": None}
app = FastAPI(title="LexWatch AI", lifespan=lifespan, **_docs)
app.add_middleware(TokenAuthMiddleware)
app.add_middleware(TraceContextMiddleware)  # 바깥쪽: 거절된 요청도 접근 로그에 남는다
register_handlers(app)
install(app)


@app.get("/health", operation_id="health")
async def health() -> dict[str, str]:
    return {"status": "ok"}


@app.post("/embed", response_model=EmbedResponse, operation_id="embed")
async def embed(req: EmbedRequest) -> EmbedResponse:
    retriever = get_retriever()
    vectors = await retriever.embed(req.texts, req.input_type)
    return EmbedResponse(vectors=vectors, provider=retriever.info)


@app.post("/classify", response_model=ClassifyResponse, operation_id="classify")
async def classify_endpoint(req: ClassifyRequest) -> ClassifyResponse:
    return await classify(req)


@app.post("/analyze", response_model=AnalyzeResponse, operation_id="analyze")
async def analyze_endpoint(req: AnalyzeRequest, request: Request) -> AnalyzeResponse:
    if os.getenv("AGENT_RUNTIME") not in ("langgraph", "deepagents"):
        return await analyze(req)
    task = asyncio.create_task(analyze(req))
    try:
        while not task.done():
            await asyncio.wait([task], timeout=0.2)
            if not task.done() and await request.is_disconnected():
                task.cancel()
        return await task
    finally:
        task.cancel()
        await asyncio.gather(task, return_exceptions=True)


@app.post("/critique", response_model=CritiqueResponse, operation_id="critique")
async def critique_endpoint(req: CritiqueRequest) -> CritiqueResponse:
    return await critique(req)


@app.post("/review-chat", response_model=ReviewChatResponse, operation_id="reviewChat")
async def review_chat_endpoint(req: ReviewChatRequest) -> ReviewChatResponse:
    return await review_chat(req)
