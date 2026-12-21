import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import game
import scenarios


def test_the_hut_has_fifteen_walls_and_a_door_in_the_middle_of_its_west_wall():
    walls, door = scenarios.hut_cells((100, 50))
    side = scenarios.HUT_SIDE
    border = {(100 + east, 50 + north) for north in range(side) for east in range(side) if east in (0, side - 1) or north in (0, side - 1)}
    assert len(walls) == 4 * (side - 1) - 1
    assert set(walls) | {door} == border
    assert door not in walls
    assert door == (100, 52)


def accepting_from_offset(first_accepted_offset, cell_x):
    calls = []

    def call_tool(tool, arguments):
        calls.append(arguments)
        accepted = arguments["width"] * arguments["height"] if arguments["x"] - cell_x >= first_accepted_offset else 0
        return {"success": True, "acceptedCellCount": accepted}

    return call_tool, calls


def test_a_spot_is_the_first_one_east_of_the_cell_where_the_game_accepts_every_cell():
    call_tool, calls = accepting_from_offset(9, cell_x=20)
    arguments, cells = scenarios.spot_near(call_tool, scenarios.WALL_DESIGNATOR, {"x": 20, "z": 7}, width=2, height=2, first_offset=6)
    assert (arguments["x"], arguments["z"]) == (29, 7)
    assert cells == [(29, 7), (30, 7), (29, 8), (30, 8)]
    assert [call["x"] for call in calls] == [26, 27, 28, 29]
    assert all(call["dryRun"] for call in calls)


def test_no_spot_east_of_the_cell_stops_with_the_size_and_the_cell():
    call_tool, _ = accepting_from_offset(1000, cell_x=20)
    with pytest.raises(SystemExit, match=r"no room for a 5x5 .* east of \(20,7\)"):
        scenarios.spot_near(call_tool, scenarios.WALL_DESIGNATOR, {"x": 20, "z": 7}, width=5, height=5)


def colonists_reply(*names):
    return {"colonists": [{"name": name, "dead": False, "factionIsPlayer": True, "position": {"x": 0, "z": 0}} for name in names], "state": {"hasCurrentGame": bool(names)}}


@pytest.fixture
def no_permission(tmp_path, monkeypatch):
    monkeypatch.delenv("GAME_FORCE_LOAD", raising=False)
    monkeypatch.setattr(game, "LOAD_PERMISSION_FILE", str(tmp_path / ".allow-load"))
    return tmp_path / ".allow-load"


def test_making_saves_over_a_game_with_living_colonists_needs_the_person_s_permission(no_permission):
    refusal = scenarios.replacing_the_game_refusal(lambda tool, arguments: colonists_reply("Ann", "Pete"))
    assert refusal.startswith("REFUSED") and "Ann, Pete" in refusal and str(no_permission) in refusal


def test_making_saves_is_allowed_with_no_living_colonist_or_with_permission(no_permission, monkeypatch):
    assert scenarios.replacing_the_game_refusal(lambda tool, arguments: colonists_reply()) is None
    no_permission.write_text("")
    assert scenarios.replacing_the_game_refusal(lambda tool, arguments: colonists_reply("Ann")) is None
    no_permission.unlink()
    monkeypatch.setenv("GAME_FORCE_LOAD", "1")
    assert scenarios.replacing_the_game_refusal(lambda tool, arguments: colonists_reply("Ann")) is None
