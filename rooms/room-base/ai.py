"""A tiny client for the language model of the platform (Ollama's /api/chat)."""
import json
import os
import urllib.request

# Both are set by the platform for rooms with "usesAi" in room.json.
AI_URL = os.environ.get("PWNLABS_AI_URL", "http://127.0.0.1:11434").rstrip("/")
AI_MODEL = os.environ.get("PWNLABS_AI_MODEL", "qwen3.5:9b")


class AiUnavailable(Exception):
    """The model did not answer. The message can be shown to the player."""


def chat(messages: list[dict], tools: list[dict] | None = None, temperature: float = 0, words: int = 300) -> dict:
    """One turn of the conversation. Returns the model's message, maybe with tool_calls."""
    body = {
        "model": AI_MODEL, "messages": messages, "tools": tools or [], "stream": False,
        "think": False,  # answers in a second or two instead of half a minute
        "keep_alive": "15m",
        "options": {"temperature": temperature, "num_ctx": 6144, "num_predict": words},
    }
    call = urllib.request.Request(AI_URL + "/api/chat", json.dumps(body).encode(), {"Content-Type": "application/json"})
    try:
        # The first call may have to load the model into memory.
        with urllib.request.urlopen(call, timeout=180) as response:
            return json.load(response)["message"]
    except (OSError, ValueError, KeyError) as error:
        if getattr(error, "code", 0) == 429:
            raise AiUnavailable("You have no AI answers left in this session. Ask your teacher for more.") from error
        raise AiUnavailable("The assistant does not answer. Tell your teacher: the AI model of the server may be off.") from error


def tool(name: str, description: str, **parameters: str) -> dict:
    """Describes a tool to the model; every parameter is a required string."""
    return {"type": "function", "function": {
        "name": name, "description": description,
        "parameters": {
            "type": "object",
            "properties": {key: {"type": "string", "description": text} for key, text in parameters.items()},
            "required": list(parameters),
        },
    }}
