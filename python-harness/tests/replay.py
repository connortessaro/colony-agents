import json
from pathlib import Path
from typing import Any

FIXTURES = Path(__file__).parent / "fixtures"


def request_key(tool: str, args: dict[str, Any]) -> str:
    return tool + " " + json.dumps(args, sort_keys=True)


class ReplayTransport:
    def __init__(self, recording: list[dict[str, Any]]):
        self.replies = {request_key(entry["tool"], entry["args"]): entry["reply"] for entry in recording}
        self.calls: list[tuple[str, dict[str, Any]]] = []

    def __call__(self, method: str, params: dict[str, Any], timeout_seconds: float) -> dict[str, Any]:
        self.calls.append((params["name"], params["arguments"]))
        return self.replies[request_key(params["name"], params["arguments"])]

    def tools_called(self) -> list[str]:
        return [tool for tool, _ in self.calls]

    def set_reply(self, tool: str, args: dict[str, Any], result: Any) -> None:
        text = json.dumps(result)
        self.replies[request_key(tool, args)] = {"result": {"content": [{"type": "text", "text": text}]}}

    def reply_for(self, tool: str, args: dict[str, Any]) -> Any:
        return json.loads(self.replies[request_key(tool, args)]["result"]["content"][0]["text"])


def load_recording(name: str = "game_recording.json") -> list[dict[str, Any]]:
    return json.loads((FIXTURES / name).read_text())
