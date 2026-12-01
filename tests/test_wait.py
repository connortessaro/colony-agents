import json
import sys
from typing import Any

import pytest

from rimworld_agent import cli
from rimworld_agent.client import GameClient
from rimworld_agent.waits import WaitAlreadyRunning, wait_game_hours
from tests.replay import ReplayTransport

WAIT_ARGS = {"maxGameHours": 2.0, "maxSeconds": 90, "pause": "always"}
STALE_WAIT_REPLY = {"ok": False, "error": "A wait is already in progress."}


@pytest.fixture
def replay() -> ReplayTransport:
    return ReplayTransport([])


def test_wait_asks_the_game_to_pause_when_the_wait_ends_within_90_seconds(
    replay: ReplayTransport, tool_list: list[dict[str, Any]]
):
    replay.set_reply("wait_for_event", WAIT_ARGS, {"stoppedBy": "timeout", "_paused": True})

    wait_game_hours(GameClient(tool_list, replay), 2.0)

    assert replay.calls == [("wait_for_event", WAIT_ARGS)]


def test_a_wait_left_running_by_a_killed_command_is_reported_as_stale(
    replay: ReplayTransport, tool_list: list[dict[str, Any]]
):
    replay.set_reply("wait_for_event", WAIT_ARGS, STALE_WAIT_REPLY)

    with pytest.raises(WaitAlreadyRunning):
        wait_game_hours(GameClient(tool_list, replay), 2.0)


def test_a_stale_wait_sent_as_a_tool_error_is_reported_as_stale(
    replay: ReplayTransport, tool_list: list[dict[str, Any]]
):
    replay.replies["wait_for_event " + json.dumps(WAIT_ARGS, sort_keys=True)] = {
        "result": {"isError": True, "content": [{"type": "text", "text": json.dumps(STALE_WAIT_REPLY)}]}
    }

    with pytest.raises(WaitAlreadyRunning):
        wait_game_hours(GameClient(tool_list, replay), 2.0)


def test_rw_wait_on_a_stale_wait_exits_with_an_error_and_prints_no_state(
    replay: ReplayTransport,
    tool_list: list[dict[str, Any]],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
):
    replay.set_reply("wait_for_event", WAIT_ARGS, STALE_WAIT_REPLY)
    monkeypatch.setattr(cli, "load_tool_list", lambda: tool_list)
    monkeypatch.setattr(cli, "GameClient", lambda tools: GameClient(tools, replay))
    monkeypatch.setattr(sys, "argv", ["rw", "wait", "2"])

    with pytest.raises(SystemExit) as exit_info:
        cli.main()

    output = capsys.readouterr()
    assert exit_info.value.code == 1
    assert output.out == ""
    assert replay.tools_called() == ["wait_for_event"]
