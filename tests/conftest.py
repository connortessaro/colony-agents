import json
from collections.abc import Callable
from contextlib import redirect_stderr, redirect_stdout
from dataclasses import dataclass
from io import StringIO
from typing import Any

import pytest

from rimworld_agent import cli
from rimworld_agent.client import GameClient, Transport
from tests.replay import FIXTURES, ReplayTransport


@dataclass(frozen=True)
class RwResult:
    exit_code: int | str | None
    out: str
    err: str


RunRw = Callable[[list[str], Transport], RwResult]


@pytest.fixture
def tool_list() -> list[dict[str, Any]]:
    return json.loads((FIXTURES / "tools.json").read_text())


@pytest.fixture
def schemas(tool_list: list[dict[str, Any]]) -> dict[str, dict[str, Any]]:
    return {tool["name"]: tool["inputSchema"] for tool in tool_list}


@pytest.fixture
def replay() -> ReplayTransport:
    return ReplayTransport([])


@pytest.fixture
def client(replay: ReplayTransport, tool_list: list[dict[str, Any]]) -> GameClient:
    return GameClient(tool_list, replay)


@pytest.fixture
def run_rw(tool_list: list[dict[str, Any]]) -> RunRw:
    def run(argv: list[str], transport: Transport) -> RwResult:
        out = StringIO()
        err = StringIO()
        exit_code: int | str | None = 0
        with redirect_stdout(out), redirect_stderr(err):
            try:
                cli.main(argv, make_client=lambda: GameClient(tool_list, transport))
            except SystemExit as exit_info:
                exit_code = exit_info.code
        return RwResult(exit_code, out.getvalue(), err.getvalue())

    return run
