import json
from typing import Any

import pytest

from rimworld_agent.client import (
    GameClient,
    GameRefused,
    GameServerError,
    NothingSent,
    read_json_rpc_reply,
)
from rimworld_agent.orders import choose_option
from tests.conftest import RunRw
from tests.replay import ReplayTransport, request_key

OVERWRITE_WARNING = {
    "ok": False,
    "overwriteWarning": True,
    "name": "pre-raid-auto",
    "existingSavedAt": "2026-11-30 09:12",
    "message": "A save named pre-raid-auto already exists.",
}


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
    replay: ReplayTransport, run_rw: RunRw
):
    replay.set_reply("save_game", {"name": "pre-raid-auto"}, OVERWRITE_WARNING)

    result = run_rw(["call", "save_game", '{"name": "pre-raid-auto"}'], replay)

    assert result.exit_code == 1
    assert result.out == ""
    assert result.err != ""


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
    replay: ReplayTransport, run_rw: RunRw
):
    result = run_rw(["call", "get_pawn", '{"idd": "Human997"}'], replay)

    assert result.exit_code == 2
    assert result.out == ""
    assert replay.calls == []


def test_a_wrong_argument_and_an_unmatched_order_are_both_nothing_sent(
    client: GameClient,
):
    with pytest.raises(NothingSent):
        client.call_tool("get_pawn", {"idd": "Human997"})
    with pytest.raises(NothingSent):
        choose_option((), "rescue")


def test_a_tool_error_whose_text_is_json_raises_game_refused_with_the_parsed_reply(
    replay: ReplayTransport, client: GameClient
):
    pawn_not_found = {"ok": False, "error": "Pawn not found."}
    replay.replies[request_key("get_pawn", {"id": "Human0"})] = {
        "result": {"isError": True, "content": [{"type": "text", "text": json.dumps(pawn_not_found)}]}
    }

    with pytest.raises(GameRefused) as refused:
        client.call_tool("get_pawn", {"id": "Human0"})

    assert refused.value.reply == pawn_not_found


def test_a_tool_error_in_plain_text_raises_game_server_error_and_not_game_refused(
    replay: ReplayTransport, client: GameClient
):
    replay.replies[request_key("get_pawn", {"id": "Human0"})] = {
        "result": {"isError": True, "content": [{"type": "text", "text": "the game crashed"}]}
    }

    with pytest.raises(GameServerError) as failed:
        client.call_tool("get_pawn", {"id": "Human0"})

    assert not isinstance(failed.value, GameRefused)
