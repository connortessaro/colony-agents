import json
import subprocess
from dataclasses import dataclass
from pathlib import Path
from typing import Any

REPO = Path(__file__).resolve().parents[2]
DUMPER_PROJECT = REPO / "mods" / "ColonyAgents" / "Tools" / "OverseerRequest"
FIELDS_INSPECT_SENDS = ("model", "messages", "tools", "tool_choice", "temperature", "max_tokens", "stream")


@dataclass(frozen=True)
class OverseerRequest:
    system: str
    tools: list[dict[str, Any]]
    temperature: float
    max_tokens: int
    extra_body: dict[str, Any]


def parse_request_body(body: str) -> OverseerRequest:
    request = json.loads(body)
    return OverseerRequest(
        system=next(message["content"] for message in request["messages"] if message["role"] == "system"),
        tools=request["tools"],
        temperature=request["temperature"],
        max_tokens=request["max_tokens"],
        extra_body={key: value for key, value in request.items() if key not in FIELDS_INSPECT_SENDS},
    )


def dotnet() -> str:
    user_install = Path.home() / ".dotnet" / "dotnet"
    return str(user_install) if user_install.exists() else "dotnet"


def load_overseer_request(base_url: str) -> OverseerRequest:
    finished = subprocess.run(
        [dotnet(), "run", "--project", str(DUMPER_PROJECT), "--", base_url],
        capture_output=True,
        text=True,
        check=True,
    )
    return parse_request_body(finished.stdout)
