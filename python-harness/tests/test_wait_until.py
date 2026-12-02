import json
import shlex
import sys
from typing import Any

import pytest

from rimworld_agent import cli
from rimworld_agent.client import GameClient
from rimworld_agent.waits import (
    parse_stop_condition,
    read_pausing_dialog,
    stopped_by_dialog,
    wait_until,
)

TICKS_PER_HOUR = 2500
SMITH = "Human997"
WASP = "Human105790"
SMITH_CELL = (121, 111)
RAIDER_START_CELLS_AWAY = 40
RAIDER_CELLS_PER_TICK = 2 / 50


class FakeGame:
    def __init__(self, real_seconds_per_wait: float = 0.5):
        self.tick = 0
        self.real_seconds = 0.0
        self.real_seconds_per_wait = real_seconds_per_wait
        self.calls: list[tuple[str, dict[str, Any]]] = []
        self.event_at_wait: dict[int, str] = {}
        self.smith_hurt_at_tick: int | None = None
        self.smith_bleeds_at_tick: int | None = None
        self.windows: list[dict[str, Any]] = []
        self.raider_start_cells_away = RAIDER_START_CELLS_AWAY
        self.every_wait_ends_on_a_dialog = False

    def clock(self) -> float:
        return self.real_seconds

    def waits(self) -> list[dict[str, Any]]:
        return [args for tool, args in self.calls if tool == "wait_for_event"]

    def raider_cells_away(self) -> int:
        return round(self.raider_start_cells_away - self.tick * RAIDER_CELLS_PER_TICK)

    def answer(self, tool: str, args: dict[str, Any]) -> Any:
        if tool == "wait_for_event" and self.every_wait_ends_on_a_dialog:
            return {"ok": True, "event": True, "cause": "forcePaused", "ticksWaited": 0}
        if tool == "wait_for_event":
            ticks = round(args["maxGameHours"] * TICKS_PER_HOUR)
            self.tick += ticks
            self.real_seconds += min(self.real_seconds_per_wait, args["maxSeconds"])
            cause = self.event_at_wait.get(len(self.waits()), "timeout")
            return {
                "ok": True,
                "event": cause != "timeout",
                "cause": cause,
                "ticksWaited": ticks,
            }
        if tool == "list_colonists":
            hurt = (
                self.smith_hurt_at_tick is not None
                and self.tick >= self.smith_hurt_at_tick
            )
            return {
                "colonists": [
                    {"id": SMITH, "name": "Smith", "health": 80 if hurt else 100}
                ]
            }
        if tool == "list_things":
            return {
                "things": [
                    {
                        "id": SMITH,
                        "def": "Human",
                        "x": SMITH_CELL[0],
                        "z": SMITH_CELL[1],
                    },
                    {"id": "Boomrat1", "def": "Boomrat", "x": 121, "z": 110},
                    {
                        "id": "Human500",
                        "def": "Human",
                        "hostile": True,
                        "downed": True,
                        "x": 121,
                        "z": 112,
                    },
                    {
                        "id": WASP,
                        "def": "Human",
                        "hostile": True,
                        "x": SMITH_CELL[0],
                        "z": SMITH_CELL[1] - self.raider_cells_away(),
                    },
                ]
            }
        if tool == "get_pawn" and args == {"id": SMITH, "tab": "health"}:
            if (
                self.smith_bleeds_at_tick is not None
                and self.tick >= self.smith_bleeds_at_tick
            ):
                return {
                    "bleedRatePerDay": 2.0,
                    "hediffs": [{"label": "Blood loss (moderate)", "severity": 0.2}],
                }
            return {"hediffs": []}
        if tool == "list_windows":
            return {"ok": True, "windows": self.windows}
        raise AssertionError(f"the fake game has no reply for {tool} {args}")

    def __call__(
        self, method: str, params: dict[str, Any], timeout_seconds: float
    ) -> dict[str, Any]:
        self.calls.append((params["name"], params["arguments"]))
        reply = self.answer(params["name"], params["arguments"])
        return {"result": {"content": [{"type": "text", "text": json.dumps(reply)}]}}


@pytest.fixture
def game() -> FakeGame:
    return FakeGame()


@pytest.fixture
def client(game: FakeGame, tool_list: list[dict[str, Any]]) -> GameClient:
    return GameClient(tool_list, game)


def test_a_wait_until_a_hostile_is_close_stops_at_the_first_step_at_or_under_the_limit(
    game: FakeGame, client: GameClient
):
    outcome = wait_until(
        client, 2.0, parse_stop_condition("hostile-within:15"), game.clock
    )

    assert outcome.stopped_because == "hostile-within:15"
    assert outcome.detail == {"hostileId": WASP, "colonistId": SMITH, "cells": 14}
    assert game.tick == 650
    assert outcome.game_hours == pytest.approx(650 / TICKS_PER_HOUR)
    assert {args["maxGameHours"] for args in game.waits()} == {0.02}


def test_a_condition_that_already_holds_stops_before_any_game_time_runs(
    game: FakeGame, client: GameClient
):
    outcome = wait_until(
        client, 2.0, parse_stop_condition("hostile-within:50"), game.clock
    )

    assert outcome.stopped_because == "hostile-within:50"
    assert outcome.game_hours == 0
    assert game.waits() == []


def test_a_wait_until_hurt_stops_when_a_colonist_loses_health(
    game: FakeGame, client: GameClient
):
    game.smith_hurt_at_tick = 300

    outcome = wait_until(client, 2.0, parse_stop_condition("hurt"), game.clock)

    assert outcome.stopped_because == "hurt"
    assert outcome.detail == {"colonistId": SMITH, "healthBefore": 100, "healthNow": 80}
    assert game.tick >= 300
    assert game.tick - game.waits()[-1]["maxGameHours"] * TICKS_PER_HOUR < 300


def test_a_wait_until_bleeding_under_stops_when_death_from_bleeding_is_close(
    game: FakeGame, client: GameClient
):
    game.smith_bleeds_at_tick = 500

    outcome = wait_until(
        client, 2.0, parse_stop_condition("bleeding-under:10"), game.clock
    )

    assert outcome.stopped_because == "bleeding-under:10"
    assert outcome.detail is not None
    assert outcome.detail["colonistId"] == SMITH
    assert outcome.detail["hoursToDeath"] == pytest.approx((1 - 0.2) / 2.0 * 24)


def test_a_wait_that_reaches_its_hours_stops_on_the_exact_hour(
    game: FakeGame, client: GameClient
):
    game.raider_start_cells_away = 300

    outcome = wait_until(
        client, 0.05, parse_stop_condition("hostile-within:15"), game.clock
    )

    assert outcome.stopped_because == "timeout"
    assert game.tick == 125
    assert [args["maxGameHours"] for args in game.waits()] == [0.02, 0.02, 0.01]


def test_a_game_event_ends_the_wait_with_the_game_cause(
    game: FakeGame, client: GameClient
):
    game.event_at_wait[3] = "letter"

    outcome = wait_until(
        client, 2.0, parse_stop_condition("hostile-within:15"), game.clock
    )

    assert outcome.stopped_because == "letter"
    assert len(game.waits()) == 3


def test_the_wait_ends_within_its_real_time_budget(tool_list: list[dict[str, Any]]):
    game = FakeGame(real_seconds_per_wait=20)
    game.raider_start_cells_away = 300

    outcome = wait_until(
        GameClient(tool_list, game), 2.0, parse_stop_condition("hurt"), game.clock
    )

    assert outcome.stopped_because == "realTimeLimit"
    assert game.real_seconds <= 90
    assert all(args["maxSeconds"] >= 5 for args in game.waits())


@pytest.mark.parametrize(
    "text", ["hostile-within", "hurt:3", "bleeding-under:soon", "fly:2"]
)
def test_a_wrong_condition_is_refused(text: str):
    with pytest.raises(ValueError):
        parse_stop_condition(text)


CHOICE_DIALOG = {
    "index": 4,
    "type": "Dialog_NodeTree",
    "forcePause": True,
    "kind": "choice",
    "title": "Refugee chased",
    "text": "A refugee asks to join.",
    "options": [
        {"index": 0, "label": "Accept", "disabled": True, "disabledReason": "no bed"},
        {"index": 1, "label": "Reject"},
    ],
}
MESSAGE_BOX = {
    "index": 5,
    "type": "Dialog_MessageBox",
    "forcePause": True,
    "kind": "messageBox",
    "buttons": [{"key": "A", "label": "OK"}],
}
INSPECT_TAB = {
    "index": 1,
    "type": "MainTabWindow_Inspect",
    "forcePause": False,
    "kind": "other",
}


def fix_call(fix: str) -> tuple[str, dict[str, Any]]:
    words = shlex.split(fix)
    assert words[:4] == ["uv", "run", "rw", "call"]
    return words[4], json.loads(words[5])


def test_only_a_forced_pause_after_zero_ticks_counts_as_a_dialog_stop():
    assert stopped_by_dialog({"cause": "forcePaused", "ticksWaited": 0})
    assert not stopped_by_dialog({"cause": "forcePaused", "ticksWaited": 120})
    assert not stopped_by_dialog({"cause": "timeout", "ticksWaited": 0})


def test_a_choice_dialog_is_answered_with_its_first_enabled_option(
    game: FakeGame, client: GameClient
):
    game.windows = [INSPECT_TAB, CHOICE_DIALOG]

    dialog = read_pausing_dialog(client)

    assert dialog is not None
    assert dialog.title == "Refugee chased"
    assert dialog.choices == ("0 Accept (disabled: no bed)", "1 Reject")
    assert fix_call(dialog.fix) == ("window_action", {"option": "1"})


def test_the_top_dialog_is_the_one_window_action_answers(
    game: FakeGame, client: GameClient
):
    game.windows = [CHOICE_DIALOG, MESSAGE_BOX, INSPECT_TAB]

    dialog = read_pausing_dialog(client)

    assert dialog is not None
    assert fix_call(dialog.fix) == ("window_action", {"button": "A"})


def test_rw_wait_reads_the_dialog_when_the_wait_ends_after_zero_ticks(
    game: FakeGame,
    tool_list: list[dict[str, Any]],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
):
    game.every_wait_ends_on_a_dialog = True
    game.windows = [CHOICE_DIALOG]
    monkeypatch.setattr(cli, "load_tool_list", lambda: tool_list)
    monkeypatch.setattr(cli, "GameClient", lambda tools: GameClient(tools, game))
    monkeypatch.setattr(cli, "print_state", lambda client: None)
    monkeypatch.setattr(sys, "argv", ["rw", "wait", "2"])

    cli.main()

    assert [tool for tool, _ in game.calls] == ["wait_for_event", "list_windows"]
    assert "window_action" in capsys.readouterr().out


def test_rw_wait_until_prints_why_it_stopped(
    game: FakeGame,
    tool_list: list[dict[str, Any]],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
):
    monkeypatch.setattr(cli, "load_tool_list", lambda: tool_list)
    monkeypatch.setattr(cli, "GameClient", lambda tools: GameClient(tools, game))
    monkeypatch.setattr(cli, "print_state", lambda client: None)
    monkeypatch.setattr(
        sys, "argv", ["rw", "wait", "2", "--until", "hostile-within:15"]
    )

    cli.main()

    first_line = capsys.readouterr().out.splitlines()[0]
    printed = json.loads(first_line.removeprefix("Wait ended: "))
    assert printed["stoppedBecause"] == "hostile-within:15"
    assert printed["detail"]["cells"] == 14
    assert printed["lastWait"]["cause"] == "timeout"
