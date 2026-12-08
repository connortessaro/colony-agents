import json
import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import game

COMMAND_NAMES = ("list", "animals", "status", "ui-reset", "click", "gizmo", "look", "map", "ui", "press", "key", "open-tab")

ONE_LIVING_COLONIST = {
    "colonists": [{"name": "Snorton", "dead": False, "factionIsPlayer": True, "position": {"x": 119, "z": 125}}],
    "state": {"hasCurrentGame": True, "paused": True, "tick": 444},
    "success": True,
}

NO_LIVING_COLONIST = {
    "colonists": [{"name": "Snorton", "dead": True, "factionIsPlayer": True, "position": {"x": 119, "z": 125}}],
    "state": {"hasCurrentGame": True, "paused": True, "tick": 444},
    "success": True,
}


class FakeBridge:
    def __init__(self, replies):
        self.replies = replies
        self.calls = []

    def post_to_gabs(self, tool_name, arguments):
        if tool_name == "games_tool_names":
            return "3 tools\nrimworld_rimworld_click_cell\nrimworld_rimworld_pause_game\nrimworld_rimworld_click_ui_target\n"
        if tool_name != "games_call_tool":
            raise AssertionError("the script sent an unexpected GABS tool: " + tool_name)
        tool = arguments["tool"]
        self.calls.append((tool, arguments["arguments"]))
        if tool not in self.replies:
            raise AssertionError("the script called an unexpected game tool: " + tool)
        return json.dumps(self.replies[tool])

    def tools_called(self, tool):
        return [arguments for called, arguments in self.calls if called == tool]


@pytest.fixture
def run_command(monkeypatch, capsys, tmp_path):
    monkeypatch.delenv("GAME_FORCE_LOAD", raising=False)
    monkeypatch.setattr(game, "LOAD_PERMISSION_FILE", str(tmp_path / ".allow-load"))

    def run(words, replies=None):
        bridge = FakeBridge(replies or {})
        monkeypatch.setattr(game, "post_to_gabs", bridge.post_to_gabs)
        monkeypatch.setattr(sys, "argv", ["game.py", *words])
        exit_code = 0
        try:
            game.main()
        except SystemExit as stopped:
            exit_code = stopped.code if isinstance(stopped.code, int) else 1
        output = capsys.readouterr()
        return exit_code, output.out, output.err, bridge

    return run


def test_no_command_prints_a_usage_that_names_every_command(run_command):
    exit_code, out, _, bridge = run_command([])
    assert exit_code == 1
    for name in COMMAND_NAMES:
        assert name in out
    assert bridge.calls == []


@pytest.mark.parametrize(
    "words",
    [
        ["press"],
        ["open-tab"],
        ["click", "Snorton", "10"],
        ["click", "Snorton", "10", "--draft"],
        ["gizmo", "Snorton"],
        ["map", "1", "2"],
        ["look", "1"],
        ["key"],
    ],
)
def test_a_command_missing_its_words_prints_usage_and_sends_nothing(run_command, words):
    exit_code, _, _, bridge = run_command(words)
    assert exit_code == 1
    assert bridge.calls == []


def test_a_melee_click_is_refused_before_any_call(run_command):
    exit_code, _, _, bridge = run_command(["click", "Snorton", "10", "12", "Melee attack Canto"])
    assert exit_code == 3
    assert bridge.calls == []


def test_a_map_rectangle_over_32_cells_is_refused_before_any_call(run_command):
    exit_code, _, _, bridge = run_command(["map", "0", "0", "40", "10"])
    assert exit_code == 3
    assert bridge.calls == []


def test_key_sends_the_key_to_the_game(run_command):
    exit_code, _, _, bridge = run_command(["key", "Space"], {"rimworld_rimworld_press_key": {"success": True}})
    assert exit_code == 0
    assert bridge.tools_called("rimworld_rimworld_press_key") == [{"key": "Space"}]


def test_list_prints_only_the_tool_names_containing_the_word(run_command):
    _, out, _, _ = run_command(["list", "click"])
    assert out.split() == ["rimworld_rimworld_click_cell", "rimworld_rimworld_click_ui_target"]


def test_a_full_tool_name_is_called_with_its_json_and_the_reply_is_printed(run_command):
    reply = {"success": True, "windows": []}
    exit_code, out, _, bridge = run_command(
        ["rimworld_rimworld_get_ui_state", '{"verbose": true}'], {"rimworld_rimworld_get_ui_state": reply}
    )
    assert exit_code == 0
    assert bridge.tools_called("rimworld_rimworld_get_ui_state") == [{"verbose": True}]
    assert json.loads(out) == reply


def test_a_time_run_over_25_seconds_is_refused(run_command):
    exit_code, _, _, bridge = run_command([game.PLAY_FOR_TOOL, '{"durationMs": 60000, "speed": "Normal"}'])
    assert exit_code == 3
    assert bridge.calls == []


def test_a_load_while_a_colonist_lives_is_refused_and_names_them(run_command):
    exit_code, _, err, bridge = run_command(
        [game.LOAD_TOOL, '{"saveName": "starting-save-3"}'], {"rimworld_rimworld_list_colonists": ONE_LIVING_COLONIST}
    )
    assert exit_code == 3
    assert "Snorton" in err
    assert bridge.tools_called(game.LOAD_TOOL) == []


def test_a_load_with_every_colonist_dead_goes_ahead(run_command):
    exit_code, _, _, bridge = run_command(
        [game.LOAD_TOOL, '{"saveName": "starting-save-3"}'],
        {"rimworld_rimworld_list_colonists": NO_LIVING_COLONIST, game.LOAD_TOOL: {"success": True}},
    )
    assert exit_code == 0
    assert bridge.tools_called(game.LOAD_TOOL) == [{"saveName": "starting-save-3"}]


def test_the_load_permission_file_allows_one_load_and_is_used_up(run_command, tmp_path):
    permission_file = tmp_path / ".allow-load"
    permission_file.write_text("")
    exit_code, _, _, bridge = run_command(
        [game.LOAD_TOOL, '{"saveName": "starting-save-3"}'],
        {"rimworld_rimworld_list_colonists": ONE_LIVING_COLONIST, game.LOAD_TOOL: {"success": True}},
    )
    assert exit_code == 0
    assert bridge.tools_called(game.LOAD_TOOL) == [{"saveName": "starting-save-3"}]
    assert not permission_file.exists()


def test_a_failed_load_keeps_the_permission_file(run_command, tmp_path):
    permission_file = tmp_path / ".allow-load"
    permission_file.write_text("")
    run_command(
        [game.LOAD_TOOL, '{"saveName": "missing"}'],
        {"rimworld_rimworld_list_colonists": ONE_LIVING_COLONIST, game.LOAD_TOOL: {"success": False}},
    )
    assert permission_file.exists()


def pawn_status(name, food=79, bleeding=False):
    hediffs = [{"label": "Scratch", "part": "Left leg", "bleeding": True}] if bleeding else []
    return {
        "name": name,
        "job": "wandering.",
        "needs": {"Beauty": 49, "Food": food, "Mood": 52, "Sleep": 98},
        "hediffs": hediffs,
        "bleedRatePerDay": 35 if bleeding else 0,
        "pain": 0,
        "downed": False,
    }


def status_replies(colonists_reply, statuses, pawns_on_map=()):
    return {
        "rimworld_rimworld_list_colonists": colonists_reply,
        "rimworld_colony_pawn_status": {"pawns": statuses, "success": True},
        "rimworld_colony_map_grid": {"pawns": list(pawns_on_map), "success": True},
        "rimworld_rimworld_list_letters": {"letters": [], "success": True},
        "rimworld_rimworld_list_alerts": {"alerts": [], "success": True},
    }


def test_status_reads_the_needs_the_pawn_status_reply_carries(run_command):
    exit_code, out, _, _ = run_command(["status"], status_replies(ONE_LIVING_COLONIST, [pawn_status("Snorton")]))
    assert exit_code == 0
    assert "Snorton" in out
    assert "sleep 98" in out


def colonist_at(name, x, z):
    return {"name": name, "dead": False, "factionIsPlayer": True, "position": {"x": x, "z": z}}


THREE_COLONISTS = {
    "colonists": [colonist_at("Anna", 100, 100), colonist_at("Shad", 140, 100), colonist_at("Stanley", 100, 140)],
    "state": {"hasCurrentGame": True, "paused": True, "tick": 444},
    "success": True,
}
RAIDER_NEAR_SHAD = {"kind": "hostile", "name": "Raider", "x": 145, "z": 100, "job": "attacking."}
STATUS_OF_THREE = [pawn_status("Anna", food=11), pawn_status("Shad", food=22, bleeding=True), pawn_status("Stanley", food=33)]


def test_status_shows_every_living_colonist_and_reads_each_list_once(run_command):
    exit_code, out, _, bridge = run_command(["status"], status_replies(THREE_COLONISTS, STATUS_OF_THREE, [RAIDER_NEAR_SHAD]))
    assert exit_code == 0
    for name, food in (("Anna", "11"), ("Shad", "22"), ("Stanley", "33")):
        line_of_colonist = next(part for part in out.replace("\n", " | ").split(" | ") if part.startswith(name))
        assert food in line_of_colonist
    shad_lines = [line for line in out.splitlines() if line.startswith("Shad") and "bleeding" in line]
    assert len(shad_lines) == 1 and "Scratch" in shad_lines[0]
    assert len(bridge.tools_called("rimworld_rimworld_list_colonists")) == 1
    assert len(bridge.tools_called("rimworld_colony_pawn_status")) == 1


def test_a_hostile_is_measured_from_the_nearest_colonist(run_command):
    _, out, _, _ = run_command(["status"], status_replies(THREE_COLONISTS, STATUS_OF_THREE, [RAIDER_NEAR_SHAD]))
    hostile_part = next(part for part in out.splitlines()[0].split(" | ") if part.startswith("HOSTILE"))
    assert " 5 tiles" in hostile_part


def test_animals_lists_every_colonist_and_measures_from_the_nearest(run_command):
    _, out, _, _ = run_command(["animals"], status_replies(THREE_COLONISTS, STATUS_OF_THREE, [RAIDER_NEAR_SHAD]))
    for name in ("Anna", "Shad", "Stanley"):
        assert any(line.startswith(name) for line in out.splitlines())
    raider_line = next(line for line in out.splitlines() if "Raider" in line)
    assert " 5 tiles" in raider_line and "Shad" in raider_line
