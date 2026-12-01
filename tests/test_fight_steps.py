from typing import Any

import pytest

from rimworld_agent.client import GameClient, GameRefused
from rimworld_agent.fight_steps import (
    MapPerson,
    give_order,
    hostile_people,
    is_attacking,
    is_moving,
    move_to,
    nearest,
    read_pawn_now,
    step_time,
)
from tests.fight_game import MOVE_OPTION, FakeFightGame


@pytest.fixture
def game() -> FakeFightGame:
    game = FakeFightGame()
    game.add_pawn("Human997", 121, 111, health=80, job="attacking Wasp.")
    return game


@pytest.fixture
def client(game: FakeFightGame, tool_list: list[dict[str, Any]]) -> GameClient:
    return GameClient(tool_list, game)


def test_a_pawn_is_read_with_its_cell_health_and_job(client: GameClient):
    smith = read_pawn_now(client, "Human997")

    assert smith.cell == (121, 111)
    assert smith.health == 80
    assert is_attacking(smith)
    assert not is_moving(smith)
    assert not smith.downed and not smith.dead


def test_a_failed_get_pawn_stops_with_the_error_instead_of_reading_as_target_out(
    game: FakeFightGame, client: GameClient
):
    game.pawns_not_found.add("Human105790")

    with pytest.raises(GameRefused):
        read_pawn_now(client, "Human105790")


def test_move_to_runs_the_move_option_by_its_label_for_a_cell(game: FakeFightGame, client: GameClient):
    move_to(client, "Human997", (120, 112))

    assert game.calls == [
        ("order_pawn", {"id": "Human997", "x": 120, "z": 112}),
        ("order_pawn", {"id": "Human997", "x": 120, "z": 112, "command": MOVE_OPTION}),
    ]


def test_an_order_the_game_refuses_is_printed_and_the_fight_goes_on(
    game: FakeFightGame, client: GameClient, capsys: pytest.CaptureFixture[str]
):
    game.refused_orders["Fire at Human105790"] = "Out of range"

    give_order(client, "Human997", "Human105790", "Fire at")

    assert "Out of range" in capsys.readouterr().out


def test_step_time_waits_a_short_step_and_pauses(game: FakeFightGame, client: GameClient):
    step_time(client, 0.02)

    assert game.calls == [("wait_for_event", {"maxGameHours": 0.02, "maxSeconds": 15, "pause": "always"})]


def test_only_hostile_people_count_and_the_nearest_is_chosen(game: FakeFightGame, client: GameClient):
    game.hostile_rows = [
        {"id": "Human500", "def": "Human", "x": 121, "z": 90},
        {"id": "Warg1", "def": "Warg", "x": 121, "z": 110},
        {"id": "Human105790", "def": "Human", "x": 121, "z": 100},
    ]

    people = hostile_people(client)

    assert [person.id for person in people] == ["Human500", "Human105790"]
    assert nearest((121, 111), people) == MapPerson(id="Human105790", x=121, z=100)
