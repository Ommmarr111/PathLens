"""The internal API. Only the back-end calls it, on the management network (Phase 2 Baseline §4.6)."""
import json
import logging

from fastapi import FastAPI, Request
from fastapi.concurrency import run_in_threadpool
from fastapi.responses import JSONResponse

from .analyzer import PROMPT_VERSION, analyze
from .config import configured_model
from .contracts import bundle_errors
from .model import Model, ModelError, ModelRateLimited, ModelTimeout, ModelUnavailable

log = logging.getLogger("pathlens_ai")


def problem(status, code, title, errors=()):
    return JSONResponse({"status": status, "code": code, "title": title, "errors": list(errors)}, status_code=status)


def create_app(model: Model | None = None) -> FastAPI:
    app = FastAPI(title="PathLens AI Analysis Service", docs_url=None, redoc_url=None)

    @app.get("/health")
    async def health():
        # Healthy without a model: the container runs, and analyze says 503 model_not_configured.
        return {"status": "ok", "model": model.name if model else None, "prompt_version": PROMPT_VERSION}

    @app.post("/v1/analyze")
    async def analyze_bundle(request: Request):
        try:
            bundle = json.loads(await request.body())
        except (ValueError, RecursionError):
            return problem(400, "invalid_bundle", "The body is not JSON")
        errors = bundle_errors(bundle)
        if errors:
            return problem(400, "invalid_bundle", "The evidence bundle failed the checks", errors)
        if model is None:
            return problem(503, "model_not_configured", "No AI model is configured")

        fields = {"bundle_id": bundle["bundle_id"], "model": model.name, "prompt_version": PROMPT_VERSION}
        try:
            # The model call blocks for seconds; /health must still answer.
            answer = await run_in_threadpool(analyze, bundle, model)
        except ModelError as e:
            # Only the type and the HTTP status: a provider's message may repeat the request or the key.
            log.warning("Model call failed", extra={"fields": {**fields, "error": type(e).__name__, "provider_status": e.status}})
            if isinstance(e, ModelTimeout):
                return problem(504, "model_timeout", "The AI model did not answer in time")
            if isinstance(e, ModelRateLimited):
                return problem(503, "model_rate_limited", "The AI model refused the call because of a rate limit")
            if isinstance(e, ModelUnavailable):
                return problem(503, "model_unavailable", "The AI model could not be reached")
            return problem(502, "model_error", "The AI model answered with an error")
        log.info("Bundle analysed", extra={"fields": {**fields, "valid": answer["valid"], "error_count": len(answer["errors"])}})
        return answer

    return app


app = create_app(configured_model())
