import json
import sys
from typing import Any

import pytest

from rimworld_agent import cli
from rimworld_agent.client import GameClient
from rimworld_agent.pawn_facts import compare_speed, fight_json, read_pawn_facts
from tests.replay import ReplayTransport, load_recording

SMITH_HEALTH_ARGS = {"id": "Human997", "tab": "health"}
SMITH_LOG_ARGS = {"id": "Human997", "tab": "log"}
THRUMBO_LOG_ARGS = {"id": "Thrumbo114757", "tab": "log"}
SMITH_COMBAT_TEXTS = [
    "Smith shot Thrumbo in the head",
    "Thrumbo gored Smith in the leg",
    "Smith missed Thrumbo",
    "Thrumbo charged Smith",
]


@pytest.fixture
def replay() -> ReplayTransport:
    replay = ReplayTransport(
        load_recording("pawn_facts_replies.json") + load_recording("pawn_log_replies.json")
    )
    replay.set_reply("get_pawn", THRUMBO_LOG_ARGS, {"tab": "log", "entries": []})
    return replay


@pytest.fixture
def client(replay: ReplayTransport, tool_list: list[dict[str, Any]]) -> GameClient:
    return GameClient(tool_list, replay)


def make_smith_bleed(replay: ReplayTransport, hediffs: list[dict[str, Any]]) -> None:
    health = replay.reply_for("get_pawn", SMITH_HEALTH_ARGS)
    health["bleedRatePerDay"] = 0.42
    health["hediffs"] = health["hediffs"] + hediffs
    replay.set_reply("get_pawn", SMITH_HEALTH_ARGS, health)


def test_move_speed_is_the_value_from_the_move_speed_stat(client: GameClient):
    smith = read_pawn_facts(client, "Human997")
    thrumbo = read_pawn_facts(client, "Thrumbo114757")

    assert smith.move_speed.value == 3.53
    assert thrumbo.move_speed.value == 5.50


def test_the_faster_pawn_is_the_thrumbo_by_the_speed_gap(client: GameClient):
    smith = read_pawn_facts(client, "Human997")
    thrumbo = read_pawn_facts(client, "Thrumbo114757")

    faster_id, gap = compare_speed(smith, thrumbo)

    assert faster_id == "Thrumbo114757"
    assert gap == pytest.approx(1.97)


def test_combat_stats_come_from_the_info_card(client: GameClient):
    smith = read_pawn_facts(client, "Human997")
    thrumbo = read_pawn_facts(client, "Thrumbo114757")

    assert smith.melee_damage_per_second.value == 3.08
    assert smith.shooting_accuracy_percent.value == 93.5
    assert thrumbo.sharp_armor_percent.value == 60.0
    assert smith.sharp_armor_percent.value is None
    assert smith.weapon.value == "Short bow (good)"
    assert thrumbo.weapon.value is None


def test_a_pawn_that_does_not_bleed_has_no_death_time(client: GameClient):
    smith = read_pawn_facts(client, "Human997")

    assert smith.bleeding is False
    assert smith.bleed_rate_per_day.value == 0
    assert smith.hours_to_death_from_bleeding.value is None


def test_hours_to_death_follow_the_blood_loss_formula(
    replay: ReplayTransport, client: GameClient
):
    make_smith_bleed(replay, [{"label": "Blood loss (minor)", "severity": 0.18}])

    smith = read_pawn_facts(client, "Human997")

    assert smith.bleeding is True
    assert smith.blood_loss_severity.value == 0.18
    assert smith.hours_to_death_from_bleeding.value == pytest.approx(
        (1 - 0.18) / 0.42 * 24
    )


def test_bleeding_with_no_blood_loss_number_gives_an_unknown_death_time(
    replay: ReplayTransport, client: GameClient
):
    make_smith_bleed(
        replay,
        [{"label": "Cut", "severity": 3.0, "part": "left leg", "bleedRate": 0.42}],
    )

    smith = read_pawn_facts(client, "Human997")

    assert smith.bleeding is True
    assert smith.blood_loss_severity.value is None
    assert smith.hours_to_death_from_bleeding.value is None


def test_every_number_in_the_json_names_where_it_came_from(
    replay: ReplayTransport, client: GameClient
):
    make_smith_bleed(replay, [{"label": "Blood loss (minor)", "severity": 0.18}])

    printed = fight_json(
        read_pawn_facts(client, "Human997"), read_pawn_facts(client, "Thrumbo114757")
    )

    for pawn in printed["pawns"]:
        numbers = [
            key
            for key, value in pawn.items()
            if isinstance(value, (int, float)) and not isinstance(value, bool)
        ]
        assert numbers
        assert all(key in pawn["from"] for key in numbers)
    assert "speedGapCellsPerSecond" in printed["from"]


def test_the_fight_holds_the_three_newest_combat_lines_of_each_pawn(
    replay: ReplayTransport, client: GameClient
):
    log = replay.reply_for("get_pawn", SMITH_LOG_ARGS)
    combat = [
        {"tick": 4140000 - 1000 * age, "type": "combat", "text": text}
        for age, text in enumerate(SMITH_COMBAT_TEXTS)
    ]
    replay.set_reply("get_pawn", SMITH_LOG_ARGS, {**log, "entries": combat + log["entries"]})

    printed = fight_json(
        read_pawn_facts(client, "Human997"), read_pawn_facts(client, "Thrumbo114757")
    )

    smith, thrumbo = printed["pawns"]
    assert smith["recentCombat"] == SMITH_COMBAT_TEXTS[:3]
    assert thrumbo["recentCombat"] == []
    assert "recentCombat" in smith["from"]


def test_rw_fight_reads_two_pawns_with_ten_calls(
    replay: ReplayTransport,
    tool_list: list[dict[str, Any]],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
):
    monkeypatch.setattr(cli, "load_tool_list", lambda: tool_list)
    monkeypatch.setattr(cli, "GameClient", lambda tools: GameClient(tools, replay))
    monkeypatch.setattr(
        sys, "argv", ["rw", "fight", "Human997", "Thrumbo114757", "--json"]
    )

    cli.main()

    printed = json.loads(capsys.readouterr().out)
    assert printed["fasterId"] == "Thrumbo114757"
    assert len(replay.calls) == 10
