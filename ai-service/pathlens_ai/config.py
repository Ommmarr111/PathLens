"""Settings, from environment variables only."""
import os

from .gemini import GeminiModel

# Why this one, and how to switch: docs/ai-model-switch.md (D-081). compose.yaml has the same default.
DEFAULT_MODEL = "gemini-3.5-flash-lite"
# Below the 60 s that the back-end waits (AiService:TimeoutSeconds), so it gets this service's answer, not a timeout.
DEFAULT_TIMEOUT_S = 55


def configured_model(env=os.environ):
    """The model of AI_MODEL, or None without AI_MODEL_API_KEY: the platform also starts without a key."""
    api_key = env.get("AI_MODEL_API_KEY", "").strip()
    if not api_key:
        return None
    timeout_s = float(env.get("AI_MODEL_TIMEOUT_S") or DEFAULT_TIMEOUT_S)
    if not 1 <= timeout_s <= 600:
        raise ValueError("AI_MODEL_TIMEOUT_S must be between 1 and 600")
    return GeminiModel(env.get("AI_MODEL") or DEFAULT_MODEL, api_key, timeout_s)
