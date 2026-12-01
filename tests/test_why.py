import json
import sys
from typing import Any

import pytest

from rimworld_agent import cli
from rimworld_agent.client import GameClient
from rimworld_agent.why import read_why, why_json
from tests.replay import ReplayTransport, load_recording

SMITH = "Human997"
NEAR_SMITH_ARGS = {"category": "pawn", "nearId": SMITH, "limit": 1000}
SMITH_ON_THE_MAP = {"id": SMITH, "def": "Human", "x": 121, "z": 111, "distance": 0}
WASP = {
    "id": "Human105790",
    "label": "Wasp<color=#999999FF>, Pirate</color>",
    "def": "Human",
    "hostile": True,
    "x": 127,
    "z": 103,
    "distance": 10,
}
DOWNED_RAIDER = {**WASP, "id": "Human500", "downed": True, "distance": 3}


def area_list(*hold_areas: tuple[str, int]) -> dict[str, Any]:
    return {
        "ok": True,
        "areas": [{"label": "Home", "kind": "Area_Home", "cells": 400}]
        + [
            {"label": label, "kind": "Area_Allowed", "cells": cells}
            for label, cells in hold_areas
        ],
    }


@pytest.fixture
def replay() -> ReplayTransport:
    replay = ReplayTransport(load_recording("pawn_log_replies.json"))
    replay.set_reply(
        "list_things",
        NEAR_SMITH_ARGS,
        {"things": [SMITH_ON_THE_MAP, DOWNED_RAIDER, WASP]},
    )
    replay.set_reply("manage_area", {"op": "list"}, area_list())
    return replay


@pytest.fixture
def client(replay: ReplayTransport, tool_list: list[dict[str, Any]]) -> GameClient:
    return GameClient(tool_list, replay)


def test_an_undrafted_pawn_near_a_hostile_with_no_hold_area_gets_warnings(
    client: GameClient,
):
    printed = why_json(read_why(client, SMITH))

    assert printed["drafted"] is False
    assert printed["hostilityResponse"] == "Attack"
    assert printed["nearestHostile"] == {
        "id": "Human105790",
        "name": "Wasp",
        "cells": 10,
    }
    assert printed["holdArea"] is None
    assert len(printed["warnings"]) == 2


def test_a_drafted_pawn_gets_no_warnings(replay: ReplayTransport, client: GameClient):
    replay.set_reply(
        "list_things",
        NEAR_SMITH_ARGS,
        {"things": [{**SMITH_ON_THE_MAP, "drafted": True}, WASP]},
    )

    printed = why_json(read_why(client, SMITH))

    assert printed["drafted"] is True
    assert printed["warnings"] == []


def test_a_held_pawn_gets_no_hold_area_warning(
    replay: ReplayTransport, client: GameClient
):
    replay.set_reply("manage_area", {"op": "list"}, area_list(("hold-Human997", 9)))

    printed = why_json(read_why(client, SMITH))

    assert printed["holdArea"] == {"label": "hold-Human997", "cells": 9}
    assert len(printed["warnings"]) == 1


def test_no_hostile_means_no_warnings(replay: ReplayTransport, client: GameClient):
    replay.set_reply(
        "list_things", NEAR_SMITH_ARGS, {"things": [SMITH_ON_THE_MAP, DOWNED_RAIDER]}
    )

    printed = why_json(read_why(client, SMITH))

    assert printed["nearestHostile"] is None
    assert printed["warnings"] == []


def test_the_recent_log_is_the_five_newest_entries(
    replay: ReplayTransport, client: GameClient
):
    recorded = replay.reply_for("get_pawn", {"id": SMITH, "tab": "log"})["entries"]

    printed = why_json(read_why(client, SMITH))

    assert printed["recentLog"] == [entry["text"] for entry in recorded[:5]]


def test_facts_the_server_cannot_give_are_null_with_a_reason(client: GameClient):
    printed = why_json(read_why(client, SMITH))

    for key in ("allowedArea", "workPriorities", "jobSource"):
        assert printed[key] is None
        assert printed["unknown"][key]


def test_rw_why_makes_four_read_calls(
    replay: ReplayTransport,
    tool_list: list[dict[str, Any]],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
):
    monkeypatch.setattr(cli, "load_tool_list", lambda: tool_list)
    monkeypatch.setattr(cli, "GameClient", lambda tools: GameClient(tools, replay))
    monkeypatch.setattr(sys, "argv", ["rw", "why", SMITH, "--json"])

    cli.main()

    printed = json.loads(capsys.readouterr().out)
    assert printed["id"] == SMITH
    assert replay.tools_called() == [
        "get_pawn",
        "get_pawn",
        "list_things",
        "manage_area",
    ]
