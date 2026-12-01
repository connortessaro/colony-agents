import json
import sys
from typing import Any

import pytest

from rimworld_agent import cli
from rimworld_agent.area_map import compass_direction, read_area_map
from rimworld_agent.client import GameClient
from tests.replay import ReplayTransport, load_recording

PAWN_LIST_ARGS = {"category": "pawn", "nearX": 121, "nearZ": 110, "limit": 1000}
WASP = {
    "id": "Human105790",
    "label": "Wasp<color=#999999FF>, Pirate</color>",
    "def": "Human",
    "x": 127,
    "z": 101,
    "faction": "Pirates of the Black Coast",
    "hostile": True,
    "kind": "PirateGunner",
}


@pytest.fixture
def replay() -> ReplayTransport:
    return ReplayTransport(load_recording("area_map_replies.json"))


@pytest.fixture
def client(replay: ReplayTransport, tool_list: list[dict[str, Any]]) -> GameClient:
    return GameClient(tool_list, replay)


def add_pawn(replay: ReplayTransport, pawn: dict[str, Any]) -> None:
    pawn_list = replay.reply_for("list_things", PAWN_LIST_ARGS)
    pawn_list["things"].append(pawn)
    replay.set_reply("list_things", PAWN_LIST_ARGS, pawn_list)


def test_the_colonist_mark_lands_on_the_cell_from_get_pawn(
    replay: ReplayTransport, client: GameClient
):
    smith = replay.reply_for("get_pawn", {"id": "Human997"})

    area_map = read_area_map(client, 121, 110, 6)

    assert area_map.mark_at(smith["x"], smith["z"]) == "@"
    assert [pawn.id for pawn in area_map.pawns if pawn.mark == "@"] == ["Human997"]


def test_the_game_grid_shows_where_no_pawn_stands(client: GameClient):
    area_map = read_area_map(client, 121, 110, 6)

    assert area_map.mark_at(121, 109) == "+"
    assert area_map.mark_at(118, 109) == "#"
    assert area_map.mark_at(115, 116) == "."


def test_the_door_reports_its_inside_and_outside_cells(client: GameClient):
    area_map = read_area_map(client, 121, 110, 6)

    [door] = area_map.doors
    assert (door.x, door.z) == (121, 109)
    assert door.inside == (121, 110)
    assert door.outside == (121, 108)


def test_a_hostile_outside_the_radius_is_listed_but_not_drawn(
    replay: ReplayTransport, client: GameClient
):
    add_pawn(replay, WASP)

    area_map = read_area_map(client, 121, 110, 6)

    [wasp] = [pawn for pawn in area_map.pawns if pawn.id == "Human105790"]
    assert wasp.mark == "!"
    assert wasp.drawn is False
    assert wasp.name == "Wasp"
    assert wasp.nearest_colonist_cells == 9
    assert all("!" not in row for row in area_map.rows)


def test_a_hostile_inside_the_radius_is_drawn(
    replay: ReplayTransport, client: GameClient
):
    add_pawn(replay, {**WASP, "x": 125, "z": 108})

    area_map = read_area_map(client, 121, 110, 6)

    assert area_map.mark_at(125, 108) == "!"


def test_animals_outside_the_radius_are_left_out(client: GameClient):
    area_map = read_area_map(client, 121, 110, 6)

    assert "GuineaPig37694" not in [pawn.id for pawn in area_map.pawns]


def test_rw_map_reads_the_area_with_one_call_per_kind_and_two_room_calls_per_door(
    replay: ReplayTransport, client: GameClient
):
    read_area_map(client, 121, 110, 6)

    assert replay.tools_called() == [
        "get_area",
        "list_colonists",
        "list_things",
        "get_room",
        "get_room",
    ]


def test_rw_map_json_gives_the_rows_top_row_first_and_the_door_sides(
    replay: ReplayTransport,
    tool_list: list[dict[str, Any]],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
):
    monkeypatch.setattr(cli, "load_tool_list", lambda: tool_list)
    monkeypatch.setattr(cli, "GameClient", lambda tools: GameClient(tools, replay))
    monkeypatch.setattr(sys, "argv", ["rw", "map", "121", "110", "6", "--json"])

    cli.main()

    printed = json.loads(capsys.readouterr().out)
    assert printed["firstX"] == 115
    assert [row["z"] for row in printed["rows"]] == list(range(116, 103, -1))
    assert printed["doors"] == [
        {
            "x": 121,
            "z": 109,
            "inside": {"x": 121, "z": 110},
            "outside": {"x": 121, "z": 108},
        }
    ]
    assert printed["pawns"][0]["id"] == "Human997"


def test_a_dead_pawn_is_neither_drawn_nor_listed(replay: ReplayTransport, client: GameClient):
    add_pawn(replay, {**WASP, "x": 125, "z": 108, "dead": True})

    area_map = read_area_map(client, 121, 110, 6)

    assert area_map.mark_at(125, 108) == "."
    assert "Human105790" not in [pawn.id for pawn in area_map.pawns]


def test_a_cell_east_and_south_of_another_is_south_east():
    assert compass_direction((0, 0), (3, -2)) == "south-east"
