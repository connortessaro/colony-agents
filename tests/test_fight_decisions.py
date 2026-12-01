from typing import Any

import pytest

from rimworld_agent.client import GameClient, GameRefused
from scripts import ambush, door_defense, duo_fight, kite
from tests.fight_game import MOVE_OPTION, FakeFightGame

SMITH = "Human997"
WASP = "Human105790"
BOW_RANGE = 23


@pytest.mark.parametrize(
    ("mode", "cells", "expected"),
    [
        ("run", 30, "approach"),
        ("shoot", 24, "approach"),
        ("approach", 20, "shoot"),
        ("run", 16, "shoot"),
        ("run", 15, "run"),
        ("shoot", 12, "shoot"),
        ("shoot", 11, "run"),
    ],
)
def test_kite_next_mode(mode: str, cells: float, expected: str):
    assert kite.next_mode(mode, cells, BOW_RANGE) == expected


@pytest.mark.parametrize(("cells", "expected"), [(24, "approach"), (23, "fire")])
def test_duo_fight_shooter_action(cells: float, expected: str):
    assert duo_fight.shooter_action(cells, BOW_RANGE) == expected


@pytest.mark.parametrize(
    ("fighter_cells", "shooter_cells", "expected"),
    [(3, 29, "charge"), (2, 10, "wait"), (10, 30, "wait")],
)
def test_duo_fight_fighter_action(fighter_cells: float, shooter_cells: float, expected: str):
    assert duo_fight.fighter_action(fighter_cells, shooter_cells, BOW_RANGE) == expected


@pytest.mark.parametrize(
    ("cells", "retreating", "expected"),
    [
        (19, True, "back to the door"),
        (18, True, "hold"),
        (5, True, "hold"),
        (7, False, "retreat inside"),
        (8, False, "fire"),
        (28, False, "fire"),
        (29, False, "hold"),
    ],
)
def test_door_defense_next_action(cells: float, retreating: bool, expected: str):
    assert door_defense.next_action(cells, retreating) == expected


@pytest.mark.parametrize(
    ("cells", "swapped", "expected"),
    [(46, False, "wait"), (45, False, "fire"), (4, False, "fire"), (3, False, "swap to club"), (50, True, "melee")],
)
def test_ambush_next_action(cells: float, swapped: bool, expected: str):
    assert ambush.next_action(cells, swapped) == expected


def test_ambush_steps_slowly_only_when_the_raider_is_far():
    assert ambush.step_hours_at(71) == 0.1
    assert ambush.step_hours_at(70) == 0.015


@pytest.fixture
def game() -> FakeFightGame:
    game = FakeFightGame()
    game.add_pawn(SMITH, 121, 111)
    return game


@pytest.fixture
def client(game: FakeFightGame, tool_list: list[dict[str, Any]]) -> GameClient:
    return GameClient(tool_list, game)


def raider_walks_north(game: FakeFightGame, start_z: int, cells_per_step: int) -> None:
    game.add_pawn(WASP, 121, start_z)

    def walk() -> None:
        game.pawns[WASP]["z"] += cells_per_step

    game.after_each_wait = walk


def test_kite_approaches_then_shoots_then_runs_as_the_raider_walks_closer(
    game: FakeFightGame, client: GameClient
):
    raider_walks_north(game, start_z=81, cells_per_step=3)

    kite.kite(client, SMITH, WASP, (130, 120), steps=8, weapon_range=BOW_RANGE)

    fire = f"Fire at {WASP}"
    assert game.orders_given() == [(SMITH, MOVE_OPTION)] * 3 + [(SMITH, fire)] * 4 + [(SMITH, MOVE_OPTION)]


def test_kite_stops_with_the_error_when_the_raider_cannot_be_read(
    game: FakeFightGame, client: GameClient, capsys: pytest.CaptureFixture[str]
):
    raider_walks_north(game, start_z=81, cells_per_step=3)
    game.pawns_not_found.add(WASP)

    with pytest.raises(GameRefused):
        kite.kite(client, SMITH, WASP, (130, 120), steps=8, weapon_range=BOW_RANGE)

    assert "raider out" not in capsys.readouterr().out


def test_kite_reports_a_downed_raider_as_out(game: FakeFightGame, client: GameClient, capsys: pytest.CaptureFixture[str]):
    raider_walks_north(game, start_z=81, cells_per_step=3)
    game.pawns[WASP]["downed"] = True

    kite.kite(client, SMITH, WASP, (130, 120), steps=8, weapon_range=BOW_RANGE)

    assert "raider out" in capsys.readouterr().out
    assert game.orders_given() == []


def test_door_defense_retreats_inside_when_the_raider_is_7_cells_away(game: FakeFightGame, client: GameClient):
    game.hostile_rows = [{"id": WASP, "def": "Human", "x": 121, "z": 104}]
    game.add_pawn(WASP, 121, 104)

    door_defense.door_defense(client, SMITH, (121, 109), (120, 112), steps=1)

    moves = [args for tool, args in game.calls if tool == "order_pawn" and args.get("command") == MOVE_OPTION]
    assert [(move["x"], move["z"]) for move in moves] == [(121, 109), (120, 112)]
