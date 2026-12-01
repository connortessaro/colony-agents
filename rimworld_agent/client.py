import json
import urllib.error
import urllib.request
from collections.abc import Callable
from pathlib import Path
from typing import Any, Protocol

from rimworld_agent.arguments import ArgumentProblem, ToolSchemas, check_arguments

SERVER_URL = "http://localhost:8787/mcp"
CACHE_DIR = Path(__file__).resolve().parent.parent / ".cache"
TOOLS_CACHE = CACHE_DIR / "tools.json"
DEFAULT_TIMEOUT_SECONDS = 90

Transport = Callable[[str, dict[str, Any], float], dict[str, Any]]


class ToolCaller(Protocol):
    def call_tool(
        self,
        name: str,
        args: dict[str, Any],
        timeout_seconds: float = DEFAULT_TIMEOUT_SECONDS,
    ) -> Any: ...


class GameServerError(Exception):
    pass


class GameRefused(GameServerError):
    def __init__(self, tool_name: str, reply: dict[str, Any]):
        self.tool_name = tool_name
        self.reply = reply
        reason = reply.get("error") or reply.get("message") or "no reason given"
        super().__init__(f"`{tool_name}` refused: {reason}")


class NothingSent(Exception):
    pass


class RefusedCall(NothingSent):
    def __init__(self, tool_name: str, problems: list[ArgumentProblem]):
        self.tool_name = tool_name
        self.problems = problems
        lines = [f"Refused the `{tool_name}` call. Nothing was sent to the game."]
        lines += [f"  {problem}" for problem in problems]
        lines.append(f"See the arguments with: uv run rw tools {tool_name}")
        super().__init__("\n".join(lines))


def read_json_rpc_reply(raw: str) -> dict[str, Any]:
    if raw.startswith("{"):
        return json.loads(raw)
    data_lines = [
        line.removeprefix("data: ")
        for line in raw.splitlines()
        if line.startswith("data: ")
    ]
    if not data_lines:
        raise GameServerError(f"the game server sent no JSON: {raw[:300]}")
    return json.loads(data_lines[-1])


def post_json_rpc(
    method: str, params: dict[str, Any], timeout_seconds: float
) -> dict[str, Any]:
    body = json.dumps(
        {"jsonrpc": "2.0", "id": 1, "method": method, "params": params}
    ).encode()
    request = urllib.request.Request(
        SERVER_URL,
        body,
        {
            "Content-Type": "application/json",
            "Accept": "application/json, text/event-stream",
        },
    )
    try:
        with urllib.request.urlopen(request, timeout=timeout_seconds) as response:
            raw = response.read().decode()
    except (urllib.error.URLError, TimeoutError, ConnectionError) as error:
        raise GameServerError(
            f"cannot reach the game server at {SERVER_URL}: {error}"
        ) from error
    return read_json_rpc_reply(raw)


def fetch_tool_list(transport: Transport = post_json_rpc) -> list[dict[str, Any]]:
    reply = transport("tools/list", {}, DEFAULT_TIMEOUT_SECONDS)
    if "result" not in reply:
        raise GameServerError(f"tools/list failed: {reply.get('error')}")
    return reply["result"]["tools"]


def load_tool_list(refresh: bool = False) -> list[dict[str, Any]]:
    if refresh or not TOOLS_CACHE.exists():
        tool_list = fetch_tool_list()
        CACHE_DIR.mkdir(exist_ok=True)
        TOOLS_CACHE.write_text(json.dumps(tool_list, indent=1))
        return tool_list
    return json.loads(TOOLS_CACHE.read_text())


def is_refusal(reply_data: Any) -> bool:
    if not isinstance(reply_data, dict):
        return False
    if reply_data.get("ok") is False:
        return True
    return "ok" not in reply_data and "error" in reply_data


def json_or_text(text: str) -> Any:
    try:
        return json.loads(text)
    except json.JSONDecodeError:
        return text


def schemas_from_tool_list(tool_list: list[dict[str, Any]]) -> ToolSchemas:
    return {tool["name"]: tool.get("inputSchema") or {} for tool in tool_list}


class GameClient:
    def __init__(
        self, tool_list: list[dict[str, Any]], transport: Transport = post_json_rpc
    ):
        self.tool_list = tool_list
        self.schemas = schemas_from_tool_list(tool_list)
        self.transport = transport

    def call_tool(
        self,
        name: str,
        args: dict[str, Any],
        timeout_seconds: float = DEFAULT_TIMEOUT_SECONDS,
    ) -> Any:
        problems = check_arguments(name, args, self.schemas)
        if problems:
            raise RefusedCall(name, problems)

        reply = self.transport(
            "tools/call", {"name": name, "arguments": args}, timeout_seconds
        )
        result = reply.get("result")
        if result is None:
            raise GameServerError(f"`{name}` failed: {reply.get('error')}")

        text = result["content"][0]["text"]
        reply_data = json_or_text(text)
        if result.get("isError") and isinstance(reply_data, dict):
            raise GameRefused(name, reply_data)
        if result.get("isError"):
            raise GameServerError(f"`{name}` failed: {text}")
        if is_refusal(reply_data):
            raise GameRefused(name, reply_data)
        return reply_data
