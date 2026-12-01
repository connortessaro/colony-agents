import json
import sys
from pathlib import Path
from typing import Any

import pytest

from rimworld_agent import cli, hold
from rimworld_agent.client import GameClient
from rimworld_agent.hold import Rectangle, hold_pawn, release_pawn

SMITH = "Human997"
HOLD_AREA = "hold-Human997"
CORNERS = {"minX": 118, "minZ": 110, "maxX": 124, "maxZ": 114}


class FakeGame:
    def __init__(self, area_labels: list[str], hostility_response: str = "Attack"):
        self.area_labels = area_labels
        self.hostility_response = hostility_response
        self.calls: list[tuple[str, dict[str, Any]]] = []

    def answer(self, tool: str, args: dict[str, Any]) -> dict[str, Any]:
        if tool == "manage_area" and args["op"] == "list":
            return {
                "ok": True,
                "areas": [
                    {"label": label, "kind": "Area_Allowed", "cells": 9}
                    for label in self.area_labels
                ],
            }
        if tool == "manage_area" and args["op"] in ("create", "paint"):
            return {
                "ok": True,
                "op": args["op"],
                "area": HOLD_AREA,
                "cellsAffected": 35,
                "areaCellsAfter": 35,
            }
        if tool == "get_pawn":
            return {"id": args["id"], "hostilityResponse": self.hostility_response}
        return {"ok": True}

    def __call__(
        self, method: str, params: dict[str, Any], timeout_seconds: float
    ) -> dict[str, Any]:
        self.calls.append((params["name"], params["arguments"]))
        reply = self.answer(params["name"], params["arguments"])
        return {"result": {"content": [{"type": "text", "text": json.dumps(reply)}]}}


@pytest.fixture
def holds_file(tmp_path: Path) -> Path:
    return tmp_path / "holds.json"


def test_a_new_hold_creates_the_area_assigns_it_and_sets_flee(
    tool_list: list[dict[str, Any]], holds_file: Path
):
    game = FakeGame(area_labels=["Home"])

    result = hold_pawn(
        GameClient(tool_list, game), SMITH, Rectangle(118, 110, 124, 114), holds_file
    )

    assert game.calls == [
        ("get_pawn", {"id": SMITH}),
        ("manage_area", {"op": "list"}),
        ("manage_area", {"op": "create", "label": HOLD_AREA, **CORNERS}),
        ("set_allowed_area", {"id": SMITH, "area": HOLD_AREA}),
        ("set_hostility_response", {"id": SMITH, "response": "Flee"}),
    ]
    assert result["cells"] == 35
    assert result["earlierHostilityResponse"] == "Attack"


def test_a_hold_on_an_existing_area_clears_it_and_paints_the_new_rectangle(
    tool_list: list[dict[str, Any]], holds_file: Path
):
    game = FakeGame(area_labels=["Home", HOLD_AREA])

    hold_pawn(
        GameClient(tool_list, game), SMITH, Rectangle(118, 110, 124, 114), holds_file
    )

    area_calls = [args for tool, args in game.calls if tool == "manage_area"]
    assert area_calls == [
        {"op": "list"},
        {"op": "clear", "area": HOLD_AREA},
        {"op": "paint", "area": HOLD_AREA, **CORNERS},
    ]


def test_corners_given_in_any_order_become_min_and_max():
    assert Rectangle(124, 114, 118, 110).corners() == CORNERS


def test_a_second_hold_keeps_the_response_from_before_the_first(
    tool_list: list[dict[str, Any]], holds_file: Path
):
    hold_pawn(
        GameClient(tool_list, FakeGame(["Home"], "Attack")),
        SMITH,
        Rectangle(118, 110, 124, 114),
        holds_file,
    )
    game = FakeGame(["Home", HOLD_AREA], "Flee")

    result = hold_pawn(
        GameClient(tool_list, game), SMITH, Rectangle(118, 110, 124, 114), holds_file
    )

    assert result["earlierHostilityResponse"] == "Attack"


def test_off_unassigns_deletes_the_area_and_restores_the_earlier_response(
    tool_list: list[dict[str, Any]], holds_file: Path
):
    hold_pawn(
        GameClient(tool_list, FakeGame(["Home"], "Attack")),
        SMITH,
        Rectangle(118, 110, 124, 114),
        holds_file,
    )
    game = FakeGame(["Home", HOLD_AREA])

    release_pawn(GameClient(tool_list, game), SMITH, holds_file)

    assert game.calls == [
        ("set_allowed_area", {"id": SMITH, "area": "unrestricted"}),
        ("manage_area", {"op": "list"}),
        ("manage_area", {"op": "delete", "area": HOLD_AREA, "confirm": True}),
        ("set_hostility_response", {"id": SMITH, "response": "Attack"}),
    ]
    assert json.loads(holds_file.read_text()) == {}


def test_off_with_no_record_leaves_the_response_and_skips_a_missing_area(
    tool_list: list[dict[str, Any]], holds_file: Path
):
    game = FakeGame(["Home"])

    result = release_pawn(GameClient(tool_list, game), SMITH, holds_file)

    assert game.calls == [
        ("set_allowed_area", {"id": SMITH, "area": "unrestricted"}),
        ("manage_area", {"op": "list"}),
    ]
    assert result["hostilityResponse"] is None


@pytest.mark.parametrize(
    "argv",
    [
        ["rw", "hold", SMITH, "118", "110"],
        ["rw", "hold", SMITH],
        ["rw", "hold", SMITH, "118", "110", "124", "114", "--off"],
    ],
)
def test_rw_hold_needs_four_corners_or_off_and_sends_nothing_otherwise(
    argv: list[str],
    tool_list: list[dict[str, Any]],
    monkeypatch: pytest.MonkeyPatch,
    holds_file: Path,
):
    game = FakeGame(["Home"])
    monkeypatch.setattr(cli, "load_tool_list", lambda: tool_list)
    monkeypatch.setattr(cli, "GameClient", lambda tools: GameClient(tools, game))
    monkeypatch.setattr(hold, "HOLDS_FILE", holds_file)
    monkeypatch.setattr(sys, "argv", argv)

    with pytest.raises(SystemExit) as exit_info:
        cli.main()

    assert exit_info.value.code == 2
    assert game.calls == []


def test_rw_hold_sends_the_hold_calls(
    tool_list: list[dict[str, Any]],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    holds_file: Path,
):
    game = FakeGame(["Home"])
    monkeypatch.setattr(cli, "load_tool_list", lambda: tool_list)
    monkeypatch.setattr(cli, "GameClient", lambda tools: GameClient(tools, game))
    monkeypatch.setattr(hold, "HOLDS_FILE", holds_file)
    monkeypatch.setattr(sys, "argv", ["rw", "hold", SMITH, "124", "114", "118", "110"])

    cli.main()

    assert json.loads(capsys.readouterr().out)["area"] == HOLD_AREA
    assert (
        "manage_area",
        {"op": "create", "label": HOLD_AREA, **CORNERS},
    ) in game.calls
