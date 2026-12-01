import sys
from typing import Any

import pytest

from rimworld_agent import cli
from rimworld_agent.client import GameClient, GameRefused, read_json_rpc_reply
from tests.replay import ReplayTransport

OVERWRITE_WARNING = {
    "ok": False,
    "overwriteWarning": True,
    "name": "pre-raid-auto",
    "existingSavedAt": "2026-11-30 09:12",
    "message": "A save named pre-raid-auto already exists.",
}


@pytest.fixture
def replay() -> ReplayTransport:
    return ReplayTransport([])


def test_a_reply_with_ok_false_raises_game_refused_with_the_reply(
    replay: ReplayTransport, tool_list: list[dict[str, Any]]
):
    replay.set_reply("save_game", {"name": "pre-raid-auto"}, OVERWRITE_WARNING)

    with pytest.raises(GameRefused) as refused:
        GameClient(tool_list, replay).call_tool("save_game", {"name": "pre-raid-auto"})

    assert refused.value.tool_name == "save_game"
    assert refused.value.reply == OVERWRITE_WARNING


def test_a_reply_with_ok_true_is_returned(
    replay: ReplayTransport, tool_list: list[dict[str, Any]]
):
    replay.set_reply("save_game", {"name": "fresh"}, {"ok": True, "saved": "fresh"})

    result = GameClient(tool_list, replay).call_tool("save_game", {"name": "fresh"})

    assert result == {"ok": True, "saved": "fresh"}


def test_rw_call_on_a_refused_reply_exits_1_and_prints_nothing_to_stdout(
    replay: ReplayTransport,
    tool_list: list[dict[str, Any]],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
):
    replay.set_reply("save_game", {"name": "pre-raid-auto"}, OVERWRITE_WARNING)
    monkeypatch.setattr(cli, "load_tool_list", lambda: tool_list)
    monkeypatch.setattr(cli, "GameClient", lambda tools: GameClient(tools, replay))
    monkeypatch.setattr(
        sys, "argv", ["rw", "call", "save_game", '{"name": "pre-raid-auto"}']
    )

    with pytest.raises(SystemExit) as exit_info:
        cli.main()

    output = capsys.readouterr()
    assert exit_info.value.code == 1
    assert output.out == ""
    assert output.err != ""


def test_a_reply_with_only_an_error_key_raises_game_refused(
    replay: ReplayTransport, tool_list: list[dict[str, Any]]
):
    pawn_not_found = {"error": "Pawn not found. Provide a valid 'id' or 'name'."}
    replay.set_reply("get_pawn", {"id": "Human0"}, pawn_not_found)

    with pytest.raises(GameRefused) as refused:
        GameClient(tool_list, replay).call_tool("get_pawn", {"id": "Human0"})

    assert refused.value.reply == pawn_not_found


def test_a_stream_reply_is_read_from_its_last_data_line():
    raw = 'event: message\ndata: {"jsonrpc": "2.0", "note": "first"}\n\ndata: {"jsonrpc": "2.0", "result": {"ok": true}}\n'

    assert read_json_rpc_reply(raw) == {"jsonrpc": "2.0", "result": {"ok": True}}


def test_rw_call_with_a_wrong_argument_exits_2_and_sends_nothing(
    replay: ReplayTransport,
    tool_list: list[dict[str, Any]],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
):
    monkeypatch.setattr(cli, "load_tool_list", lambda: tool_list)
    monkeypatch.setattr(cli, "GameClient", lambda tools: GameClient(tools, replay))
    monkeypatch.setattr(sys, "argv", ["rw", "call", "get_pawn", '{"idd": "Human997"}'])

    with pytest.raises(SystemExit) as exit_info:
        cli.main()

    assert exit_info.value.code == 2
    assert capsys.readouterr().out == ""
    assert replay.calls == []
