import json
import sys
from typing import Any

import pytest

from rimworld_agent import cli
from rimworld_agent.client import GameClient
from rimworld_agent.pawn_log import read_pawn_log
from tests.replay import ReplayTransport, load_recording

SMITH_LOG_ARGS = {"id": "Human997", "tab": "log"}
SMITH_SUMMARY_ARGS = {"id": "Human997"}
COMBAT_ENTRIES = [
    {
        "tick": 4136000,
        "type": "combat",
        "text": "Smith shot Wasp in the torso",
        "battle": "Smith vs Wasp",
    },
    {
        "tick": 4138000,
        "type": "combat",
        "text": "Wasp stepped on a spike trap and was killed",
        "battle": "Smith vs Wasp",
    },
    {
        "tick": 4137000,
        "type": "combat",
        "text": "Wasp hit Smith with knife",
        "battle": "Smith vs Wasp",
    },
]


@pytest.fixture
def replay() -> ReplayTransport:
    return ReplayTransport(load_recording("pawn_log_replies.json"))


@pytest.fixture
def client(replay: ReplayTransport, tool_list: list[dict[str, Any]]) -> GameClient:
    return GameClient(tool_list, replay)


def add_combat_entries(replay: ReplayTransport) -> None:
    log = replay.reply_for("get_pawn", SMITH_LOG_ARGS)
    log["entries"] = log["entries"][:5] + COMBAT_ENTRIES + log["entries"][5:]
    replay.set_reply("get_pawn", SMITH_LOG_ARGS, log)


def test_the_recorded_log_of_only_social_lines_gives_no_combat_lines(
    client: GameClient,
):
    smith = read_pawn_log(client, "Human997", count=10)

    assert smith.name == "Smith Shaffer"
    assert smith.lines == ()
    assert smith.entries_read == 30


def test_combat_lines_come_newest_first_without_social_lines(
    replay: ReplayTransport, client: GameClient
):
    add_combat_entries(replay)

    smith = read_pawn_log(client, "Human997", count=10)

    assert [line.tick for line in smith.lines] == [4138000, 4137000, 4136000]
    assert {line.kind for line in smith.lines} == {"combat"}


def test_last_keeps_only_the_newest_lines(replay: ReplayTransport, client: GameClient):
    add_combat_entries(replay)

    smith = read_pawn_log(client, "Human997", count=2)

    assert [line.tick for line in smith.lines] == [4138000, 4137000]


def test_a_dead_pawn_is_marked_dead(replay: ReplayTransport, client: GameClient):
    summary = replay.reply_for("get_pawn", SMITH_SUMMARY_ARGS)
    replay.set_reply("get_pawn", SMITH_SUMMARY_ARGS, {**summary, "dead": True})

    assert read_pawn_log(client, "Human997", count=10).dead is True


def test_rw_log_json_lists_the_newest_combat_lines_with_two_calls(
    replay: ReplayTransport,
    tool_list: list[dict[str, Any]],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
):
    add_combat_entries(replay)
    monkeypatch.setattr(cli, "load_tool_list", lambda: tool_list)
    monkeypatch.setattr(cli, "GameClient", lambda tools: GameClient(tools, replay))
    monkeypatch.setattr(sys, "argv", ["rw", "log", "Human997", "--last", "1", "--json"])

    cli.main()

    printed = json.loads(capsys.readouterr().out)
    assert printed["id"] == "Human997"
    assert printed["dead"] is False
    assert [line["tick"] for line in printed["lines"]] == [4138000]
    assert replay.tools_called() == ["get_pawn", "get_pawn"]
