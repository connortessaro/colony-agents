import json
import shlex
from dataclasses import replace
from pathlib import Path
from typing import Any

import pytest

from rimworld_agent.client import GameClient
from rimworld_agent.read_game import read_game
from rimworld_agent.snapshot import (
    Alert,
    Colonist,
    ConstructionSite,
    ForbiddenItem,
    GameSnapshot,
    Hostile,
    MaterialNeed,
    Problem,
    Room,
    StockItem,
    Thought,
)
from rimworld_agent.state import (
    find_problems,
    food_days,
    material_shortfalls,
    stock_count,
)
from tests.replay import ReplayTransport, load_recording

EMPTY_SNAPSHOT = GameSnapshot(
    paused=True,
    dialog_open=False,
    date="1st of Aprimay, 5500",
    hour=12,
    outdoor_temperature=10.0,
    colonists=(),
    rooms=(),
    hostiles=(),
    construction_sites=(),
    stock=(),
    nutrition_by_def={},
    forbidden_items=(),
    power_producers=(),
    alerts=(),
)


def make_colonist(
    colonist_id: str,
    mood: int = 60,
    mental_state: str | None = None,
    downed: bool = False,
) -> Colonist:
    return Colonist(
        id=colonist_id,
        name=colonist_id,
        mood=mood,
        food_percent=80,
        job="working",
        mental_state=mental_state,
        weapon=None,
        downed=downed,
        x=1,
        z=1,
    )


TWO_CALM_COLONISTS = (make_colonist("Human1"), make_colonist("Human2"))
TEN_DAYS_OF_MEALS = StockItem(def_name="MealSimple", label="simple meal", count=36)
MEAL_NUTRITION = {"MealSimple": 0.9}


def well_fed(snapshot: GameSnapshot) -> GameSnapshot:
    return replace(
        snapshot,
        stock=snapshot.stock + (TEN_DAYS_OF_MEALS,),
        nutrition_by_def={**MEAL_NUTRITION, **snapshot.nutrition_by_def},
    )


def run_command(fix: str) -> tuple[str, dict[str, Any]]:
    words = shlex.split(fix)
    assert words[:4] == ["uv", "run", "rw", "call"]
    return words[4], json.loads(words[5])


def kinds(problems: list[Problem]) -> list[str]:
    return [problem.kind for problem in problems]


@pytest.fixture
def replay() -> ReplayTransport:
    return ReplayTransport(load_recording())


def read_replayed_game(
    replay: ReplayTransport, tool_list: list[dict[str, Any]], tmp_path: Path
) -> GameSnapshot:
    return read_game(
        GameClient(tool_list, replay), nutrition_cache=tmp_path / "nutrition.json"
    )


def test_campfire_blueprint_with_no_wood_in_stock_is_missing_20_wood_and_reports_no_wood():
    campfire = ConstructionSite(
        id="Blueprint_Campfire1",
        builds="campfire",
        x=125,
        z=131,
        materials=(
            MaterialNeed(label="Wood", def_name="WoodLog", delivered=0, needed=20),
        ),
    )
    snapshot = well_fed(
        replace(
            EMPTY_SNAPSHOT, colonists=TWO_CALM_COLONISTS, construction_sites=(campfire,)
        )
    )

    shortfalls = material_shortfalls(snapshot)

    assert [
        (shortfall.material, shortfall.needed, shortfall.have)
        for shortfall in shortfalls
    ] == [("WoodLog", 20, 0)]
    assert kinds(find_problems(snapshot)) == ["no_wood", "missing_materials"]


def test_materials_already_in_stock_are_not_missing():
    campfire = ConstructionSite(
        id="Blueprint_Campfire1",
        builds="campfire",
        x=125,
        z=131,
        materials=(
            MaterialNeed(label="Wood", def_name="WoodLog", delivered=0, needed=20),
        ),
    )
    wood = StockItem(def_name="WoodLog", label="wood", count=25)
    snapshot = replace(EMPTY_SNAPSHOT, construction_sites=(campfire,), stock=(wood,))

    assert material_shortfalls(snapshot) == []


def test_100_elk_meat_feeds_2_colonists_for_about_one_and_a_half_days():
    meat = StockItem(def_name="Meat_Elk", label="elk meat", count=100)
    snapshot = replace(
        EMPTY_SNAPSHOT,
        colonists=TWO_CALM_COLONISTS,
        stock=(meat,),
        nutrition_by_def={"Meat_Elk": 0.05},
    )

    assert food_days(snapshot) == pytest.approx(100 * 0.05 / (2 * 1.6))
    assert kinds(find_problems(snapshot)) == ["food_runway"]


def test_room_below_freezing_is_a_cold_room():
    barracks = Room(
        id="93", role="barracks", cell_count=28, x=125, z=130, temperature=-12.0
    )
    snapshot = well_fed(
        replace(EMPTY_SNAPSHOT, colonists=TWO_CALM_COLONISTS, rooms=(barracks,))
    )

    assert kinds(find_problems(snapshot)) == ["cold_room"]


def test_forbidden_silver_comes_before_forbidden_steel_with_allow_commands():
    steel = ForbiddenItem(
        id="Steel45561", label="Steel x21", def_name="Steel", x=31, z=178
    )
    silver = ForbiddenItem(
        id="Silver42136", label="Silver x370", def_name="Silver", x=126, z=124
    )
    snapshot = well_fed(
        replace(
            EMPTY_SNAPSHOT,
            colonists=TWO_CALM_COLONISTS,
            forbidden_items=(steel, silver),
        )
    )

    problems = find_problems(snapshot)

    assert kinds(problems) == ["forbidden_useful", "forbidden_useful"]
    assert [run_command(problem.fix) for problem in problems] == [
        ("do_thing_action", {"id": "Silver42136", "label": "Allow"}),
        ("do_thing_action", {"id": "Steel45561", "label": "Allow"}),
    ]


def test_hostiles_fix_drafts_only_colonists_who_can_fight():
    colonists = (
        make_colonist("Human1"),
        make_colonist("Human2", mental_state="wandering in psychosis"),
        make_colonist("Human3", downed=True),
    )
    snapshot = well_fed(
        replace(
            EMPTY_SNAPSHOT,
            colonists=colonists,
            hostiles=(Hostile(id="Human99", label="raider"),),
        )
    )

    hostile_problem = find_problems(snapshot)[0]

    assert hostile_problem.kind == "hostiles"
    assert run_command(hostile_problem.fix) == (
        "draft",
        {"action": "draft", "ids": "Human1"},
    )


def raided(colonists: tuple[Colonist, ...], hold_areas: frozenset[str] = frozenset()) -> GameSnapshot:
    return well_fed(
        replace(
            EMPTY_SNAPSHOT,
            colonists=colonists,
            hostiles=(Hostile(id="Human99", label="raider"),),
            hold_areas=hold_areas,
        )
    )


def test_an_undrafted_colonist_with_no_hold_area_during_a_raid_is_a_rank_1_problem():
    snapshot = raided(
        (
            make_colonist("Human1"),
            replace(make_colonist("Human2"), drafted=True),
            make_colonist("Human3"),
            make_colonist("Human4", downed=True),
        ),
        hold_areas=frozenset({"hold-Human3"}),
    )

    hold_problems = [problem for problem in find_problems(snapshot) if problem.kind == "no_hold_area"]

    assert [problem.rank for problem in hold_problems] == [1]
    assert "Human1" in hold_problems[0].summary
    assert "rw hold Human1" in hold_problems[0].fix


def test_no_hold_problem_without_hostiles():
    snapshot = well_fed(replace(EMPTY_SNAPSHOT, colonists=TWO_CALM_COLONISTS))

    assert "no_hold_area" not in kinds(find_problems(snapshot))


def test_read_game_during_a_raid_reads_drafted_colonists_and_hold_areas(
    tmp_path: Path, tool_list: list[dict[str, Any]]
):
    replay = ReplayTransport(load_recording())
    raider = {"id": "Human99", "label": "raider", "def": "Human", "hostile": True, "x": 1, "z": 1}
    replay.set_reply(
        "list_things",
        {"category": "pawn", "faction": "hostile", "summary": False},
        {"things": [raider]},
    )
    colonist_ids = [
        colonist["id"]
        for colonist in replay.reply_for("list_colonists", {})["colonists"]
    ]
    replay.set_reply(
        "list_things",
        {"category": "pawn", "faction": "player"},
        {"things": [{"id": colonist_ids[0], "def": "Human", "drafted": True, "x": 1, "z": 1}]},
    )
    replay.set_reply(
        "manage_area",
        {"op": "list"},
        {
            "ok": True,
            "areas": [
                {"label": "Home", "kind": "Area_Home", "cells": 400, "mutable": False, "assignable": False},
                {"label": "hold-Human1", "kind": "Area_Allowed", "cells": 9, "mutable": True, "assignable": True},
                {"label": "hold-Human2", "kind": "Area_Allowed", "cells": 0, "mutable": True, "assignable": True},
            ],
        },
    )

    snapshot = read_game(GameClient(tool_list, replay), nutrition_cache=tmp_path / "nutrition.json")

    assert [colonist.drafted for colonist in snapshot.colonists][0] is True
    assert snapshot.hold_areas == frozenset({"hold-Human1"})


def test_problems_come_out_in_table_order():
    colonists = (
        make_colonist("Human1", mood=15),
        make_colonist("Human2", mental_state="berserk"),
    )
    snapshot = replace(
        EMPTY_SNAPSHOT,
        colonists=colonists,
        alerts=(
            Alert(
                label="Need warm clothes",
                priority="High",
                explanation="Winter is coming.",
            ),
        ),
        construction_sites=(
            ConstructionSite(
                id="B1",
                builds="campfire",
                x=1,
                z=1,
                materials=(MaterialNeed("Wood", "WoodLog", 0, 20),),
            ),
        ),
        forbidden_items=(
            ForbiddenItem(
                id="Silver1", label="Silver x10", def_name="Silver", x=1, z=1
            ),
        ),
        rooms=(
            Room(id="93", role="barracks", cell_count=28, x=1, z=1, temperature=-5.0),
        ),
        hostiles=(Hostile(id="Human99", label="raider"),),
    )

    problems = find_problems(snapshot)

    assert kinds(problems) == [
        "hostiles",
        "no_hold_area",
        "mental_break",
        "food_runway",
        "cold_room",
        "no_wood",
        "break_risk",
        "forbidden_useful",
        "missing_materials",
        "alert",
    ]
    assert [problem.rank for problem in problems] == [1, 1, 1, 2, 3, 3, 4, 5, 6, 7]


def test_alert_for_a_problem_already_found_is_not_repeated():
    snapshot = well_fed(
        replace(
            EMPTY_SNAPSHOT,
            colonists=(make_colonist("Human1", mood=10),),
            alerts=(
                Alert(
                    label="Major break risk",
                    priority="Critical",
                    explanation="Human1 may break.",
                ),
            ),
        )
    )

    assert kinds(find_problems(snapshot)) == ["break_risk"]


def test_starvation_alert_ranks_as_food_even_when_stock_looks_fine():
    snapshot = well_fed(
        replace(
            EMPTY_SNAPSHOT,
            colonists=TWO_CALM_COLONISTS,
            alerts=(
                Alert(
                    label="Starvation",
                    priority="High",
                    explanation="These colonists are starving.",
                ),
            ),
        )
    )

    problems = find_problems(snapshot)

    assert [(problem.kind, problem.rank) for problem in problems] == [
        ("food_runway", 2)
    ]


def test_recorded_game_reads_into_the_problems_a_player_sees(
    replay: ReplayTransport, tool_list: list[dict[str, Any]], tmp_path: Path
):
    snapshot = read_replayed_game(replay, tool_list, tmp_path)

    assert snapshot.date == "7th of Aprimay, 5500"
    assert [colonist.id for colonist in snapshot.colonists] == ["Human997"]
    assert [trait.label for trait in snapshot.colonists[0].traits] == ["Undergrounder"]
    assert snapshot.colonists[0].negative_thoughts[0] == Thought("Naked", -6)
    assert snapshot.rooms == ()
    assert stock_count(snapshot, "WoodLog") == 186
    assert [(building.label, building.fuel, building.capacity) for building in snapshot.fuel_buildings] == [
        ("Campfire", 15, 20)
    ]
    assert "Plant_TreeAnima" not in [tree.def_name for tree in snapshot.trees]
    assert len(snapshot.food_plants) == 20
    assert sum(plant.ready for plant in snapshot.food_plants) == 8
    assert kinds(find_problems(snapshot)) == [
        "food_runway",
        "mood",
        "mood",
        "mood",
        "forbidden_useful",
    ]


def test_reading_a_running_game_pauses_it_first(
    replay: ReplayTransport, tool_list: list[dict[str, Any]], tmp_path: Path
):
    running_status = {**replay.reply_for("get_status", {}), "paused": False}
    replay.set_reply("get_status", {}, running_status)
    replay.set_reply("set_speed", {"action": "pause"}, {"ok": True})

    snapshot = read_replayed_game(replay, tool_list, tmp_path)

    assert replay.calls[:2] == [("get_status", {}), ("set_speed", {"action": "pause"})]
    assert snapshot.paused


def test_reading_a_paused_game_never_touches_the_game_speed(
    replay: ReplayTransport, tool_list: list[dict[str, Any]], tmp_path: Path
):
    paused_status = {**replay.reply_for("get_status", {}), "paused": True}
    replay.set_reply("get_status", {}, paused_status)

    snapshot = read_replayed_game(replay, tool_list, tmp_path)

    assert "set_speed" not in replay.tools_called()
    assert snapshot.paused


def test_nutrition_is_read_once_and_then_cached(
    replay: ReplayTransport, tool_list: list[dict[str, Any]], tmp_path: Path
):
    read_replayed_game(replay, tool_list, tmp_path)
    first_read_info_cards = replay.tools_called().count("get_info_card")
    replay.calls.clear()

    read_replayed_game(replay, tool_list, tmp_path)

    assert first_read_info_cards > 0
    assert "get_info_card" not in replay.tools_called()
