from pathlib import Path
from typing import Any

import pytest

from rimworld_agent.client import GameClient
from scripts.record_game import RecordingTransport, build_parser
from tests.replay import ReplayTransport, load_recording


def recorded_calls(argv: list[str], replies: list[dict[str, Any]], tool_list: list[dict[str, Any]]) -> list[tuple[str, str]]:
    arguments = build_parser().parse_args(argv)
    transport = RecordingTransport(ReplayTransport(replies))
    arguments.record(arguments, GameClient(tool_list, transport))
    return sorted((entry["tool"], str(sorted(entry["args"].items()))) for entry in transport.recording)


def fixture_calls(replies: list[dict[str, Any]]) -> list[tuple[str, str]]:
    return sorted((entry["tool"], str(sorted(entry["args"].items()))) for entry in replies)


def test_state_records_the_calls_of_the_state_fixture(tool_list: list[dict[str, Any]]):
    replies = load_recording("game_recording.json")

    assert recorded_calls(["state"], replies, tool_list) == fixture_calls(replies)


def test_map_records_the_calls_of_the_map_fixture(tool_list: list[dict[str, Any]], tmp_path: Path):
    replies = load_recording("area_map_replies.json")

    calls = recorded_calls(["map", "121", "110", "6", "--out", str(tmp_path / "map.json")], replies, tool_list)

    assert calls == fixture_calls(replies)


def test_fight_records_the_fight_fixture_and_both_logs(tool_list: list[dict[str, Any]], tmp_path: Path):
    facts = load_recording("pawn_facts_replies.json")
    logs = [
        {"tool": "get_pawn", "args": {"id": pawn_id, "tab": "log"}, "reply": {"result": {"content": [{"type": "text", "text": '{"entries": []}'}]}}}
        for pawn_id in ("Human997", "Thrumbo114757")
    ]

    calls = recorded_calls(["fight", "Human997", "Thrumbo114757", "--out", str(tmp_path / "fight.json")], facts + logs, tool_list)

    assert calls == fixture_calls(facts + logs)


def test_log_records_the_calls_of_the_log_fixture(tool_list: list[dict[str, Any]], tmp_path: Path):
    replies = load_recording("pawn_log_replies.json")

    calls = recorded_calls(["log", "Human997", "Human157724", "--out", str(tmp_path / "log.json")], replies, tool_list)

    assert calls == fixture_calls(replies)


def test_the_state_mode_writes_to_the_state_fixture_unless_told_otherwise():
    assert build_parser().parse_args(["state"]).out == Path("tests/fixtures/game_recording.json")


def test_the_recorder_refuses_a_call_that_changes_the_game(tool_list: list[dict[str, Any]]):
    transport = RecordingTransport(ReplayTransport([]))

    with pytest.raises(SystemExit):
        GameClient(tool_list, transport).call_tool("draft", {"action": "draft", "ids": "Human997"})

    assert transport.recording == []


def test_the_recorder_answers_set_speed_itself_and_sends_nothing(tool_list: list[dict[str, Any]]):
    replay = ReplayTransport([])
    transport = RecordingTransport(replay)

    GameClient(tool_list, transport).call_tool("set_speed", {"action": "pause"})

    assert replay.calls == []
