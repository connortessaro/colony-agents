import json
import re
from dataclasses import replace
from typing import Any

import pytest

from rimworld_agent.client import GameClient
from rimworld_agent.read_game import (
    read_colonist,
    read_corpses,
    read_drug_items,
    read_food_plant,
    read_fuel_buildings,
    read_graves,
    read_material_needs,
    read_stock,
    read_traits,
    read_wild_animals,
)
from rimworld_agent.snapshot import (
    Building,
    Colonist,
    ConstructionSite,
    GameSnapshot,
    MaterialNeed,
    PlantCount,
    PowerProducer,
    Problem,
    StockItem,
    Thought,
)
from rimworld_agent.problems import find_problems
from tests.replay import ReplayTransport, load_recording
from tests.test_state import EMPTY_SNAPSHOT, make_colonist

COMMAND = re.compile(r"uv run rw call (\S+) '(\{.*?\})'")
ORDER = re.compile(r'uv run rw order (\S+) (\S+) "([^"]+)"')
SZILARD_LISTED = {"id": "Human45697", "name": "Szilard McDaniel", "mood": 29, "downed": True, "job": "resting."}
GRAVE_ROW = {"id": "Grave45539", "label": "Grave", "def": "Grave", "x": 135, "z": 126}
GRAVE_BLUEPRINT = ConstructionSite(id="Blueprint_Grave46834", builds="grave", x=137, z=126, materials=())
FUEL_ROWS = [
    {"id": "Campfire47001", "label": "Campfire", "def": "Campfire", "x": 125, "z": 131},
    {"id": "Campfire43182", "label": "Campfire", "def": "Campfire", "x": 135, "z": 121},
    {"id": "WoodFiredGenerator43794", "label": "Wood-fired generator", "def": "WoodFiredGenerator", "x": 134, "z": 133},
]
BUTCHER_TABLES = tuple(
    Building(id=f"TableButcher{number}", label="Wooden butcher table", def_name="TableButcher", x=number, z=1)
    for number in (43247, 45513, 45533)
)
SIMPLE_MEALS = StockItem(def_name="MealSimple", label="simple meal", count=36)


@pytest.fixture
def replay() -> ReplayTransport:
    return ReplayTransport(load_recording("southern_paunberium_replies.json"))


@pytest.fixture
def client(replay: ReplayTransport, tool_list: list[dict[str, Any]]) -> GameClient:
    return GameClient(tool_list, replay)


def commands_in(fix: str) -> list[tuple[str, dict[str, Any]]]:
    return [(tool, json.loads(args)) for tool, args in COMMAND.findall(fix)]


def orders_in(fix: str) -> list[tuple[str, str, str]]:
    return ORDER.findall(fix)


def kinds(problems: list[Problem]) -> list[str]:
    return [problem.kind for problem in problems]


def problems_of(kind: str, snapshot: GameSnapshot) -> list[Problem]:
    return [problem for problem in find_problems(snapshot) if problem.kind == kind]


def szilard(client: GameClient) -> Colonist:
    return read_colonist(client, SZILARD_LISTED)


def colony(client: GameClient, *colonists: Colonist) -> GameSnapshot:
    unmanaged_rows = client.call_tool("list_unmanaged_items", {"limit": 2000, "confirm": True})["items"]
    return replace(
        EMPTY_SNAPSHOT,
        colonists=colonists,
        stock=(SIMPLE_MEALS,),
        nutrition_by_def={"MealSimple": 0.9},
        drug_items=read_drug_items({}, unmanaged_rows),
    )


def test_downed_colonist_shows_low_capacities_and_conditions(client: GameClient):
    downed = szilard(client)

    assert downed.downed
    assert [(capacity.name, capacity.percent) for capacity in downed.low_capacities][:3] == [
        ("consciousness", 66),
        ("moving", 13),
        ("manipulation", 56),
    ]
    assert [hediff.label for hediff in downed.hediffs] == [
        "Go-juice addiction (withdrawal 32%)",
        "Malnutrition (minor)",
    ]


def test_go_juice_withdrawal_fix_allows_nothing_and_queues_the_administer_surgery(client: GameClient):
    snapshot = colony(client, make_colonist("Human300"), szilard(client))

    downed_problem = problems_of("downed", snapshot)[0]

    assert ("add_surgery", {"id": "Human45697", "recipe": "Administer_GoJuice"}) in commands_in(downed_problem.fix)
    assert "GoJuice45705" in downed_problem.fix
    assert ("Human300", "Human45697", "rescue") in orders_in(downed_problem.fix)
    assert ("Human300", "Human45697", "feed") not in orders_in(downed_problem.fix)


def test_forbidden_go_juice_is_allowed_before_the_surgery(client: GameClient):
    snapshot = colony(client, make_colonist("Human300"), szilard(client))
    forbidden_drugs = tuple(replace(item, forbidden=True) for item in snapshot.drug_items)

    fix = problems_of("downed", replace(snapshot, drug_items=forbidden_drugs))[0].fix

    assert [tool for tool, _ in commands_in(fix)] == ["do_thing_action", "add_surgery"]


def test_hungry_downed_colonist_needs_someone_to_feed_them(client: GameClient):
    hungry = replace(szilard(client), food_percent=30)
    snapshot = colony(client, make_colonist("Human300"), hungry)

    fix = problems_of("downed", snapshot)[0].fix

    assert ("Human300", "Human45697", "feed") in orders_in(fix)


def test_largest_fixable_thoughts_become_mood_problems(client: GameClient):
    snapshot = colony(client, make_colonist("Human300"), replace(szilard(client), downed=False))

    mood_problems = problems_of("mood", snapshot)

    assert [problem.summary.split(":")[0] for problem in mood_problems] == [
        "Go-juice withdrawal",
        "Ate corpse",
        "Colonist left unburied",
    ]
    assert [problem.rank for problem in mood_problems] == [4, 4, 4]


def test_unburied_thought_is_left_to_the_unburied_problem_when_there_is_one(
    replay: ReplayTransport, client: GameClient
):
    keep_borinwang_only(replay)
    snapshot = replace(
        colony(client, make_colonist("Human300"), replace(szilard(client), downed=False)),
        corpses=read_corpses(client, "Southern Paunberium"),
    )

    problems = find_problems(snapshot)

    assert "unburied" in kinds(problems)
    assert [problem.summary.split(":")[0] for problem in problems if problem.kind == "mood"] == [
        "Go-juice withdrawal",
        "Ate corpse",
        "Awful barracks",
    ]


def keep_borinwang_only(replay: ReplayTransport) -> None:
    corpse_args = {"category": "item", "defName": "Corpse_Human", "summary": False}
    listing = replay.reply_for("list_things", corpse_args)
    listing["things"] = [thing for thing in listing["things"] if thing["id"] == "Corpse_Human45488"]
    replay.set_reply("list_things", corpse_args, listing)


def test_colonist_corpse_with_only_a_grave_blueprint_says_to_build_that_grave(
    replay: ReplayTransport, client: GameClient
):
    keep_borinwang_only(replay)
    snapshot = replace(
        colony(client, make_colonist("Human300")),
        corpses=read_corpses(client, "Southern Paunberium"),
        graves=read_graves(client, [GRAVE_ROW], (GRAVE_BLUEPRINT,)),
    )

    unburied = problems_of("unburied", snapshot)

    assert [corpse.colonist for corpse in snapshot.corpses] == [True]
    assert [(grave.id, grave.occupant) for grave in snapshot.graves] == [
        ("Grave45539", "Kimmy, Doctor (dead)"),
        ("Blueprint_Grave46834", None),
    ]
    assert len(unburied) == 1
    assert "Blueprint_Grave46834" in unburied[0].fix


def test_corpse_of_another_faction_is_not_an_unburied_colonist(
    replay: ReplayTransport, client: GameClient
):
    keep_borinwang_only(replay)

    corpses = read_corpses(client, "Some Other Colony")

    assert [corpse.colonist for corpse in corpses] == [False]


def test_no_wood_with_fuel_buildings_points_to_trees_and_spare_wooden_buildings(client: GameClient):
    fuel_buildings = read_fuel_buildings(client, FUEL_ROWS)
    snapshot = replace(
        colony(client, make_colonist("Human300")),
        fuel_buildings=fuel_buildings,
        trees=(PlantCount(def_name="Plant_TreeBirch", label="birch tree", count=1),),
        wooden_buildings=BUTCHER_TABLES,
    )

    no_wood = problems_of("no_wood", snapshot)

    assert [(building.fuel, building.capacity, building.time_left) for building in fuel_buildings] == [
        (12, 20, "1.2 days"),
        (0, 20, None),
        (0, 75, None),
    ]
    assert len(no_wood) == 1
    assert no_wood[0].rank == 3
    assert commands_in(no_wood[0].fix) == [
        ("designate", {"designator": "Designator_Deconstruct", "id": "TableButcher43247"})
    ]


def test_wood_lying_loose_counts_as_stock():
    stock = read_stock(
        {"categories": [{"items": [{"defName": "Steel", "label": "steel", "count": 552}]}]},
        [{"id": "WoodLog46980", "label": "Wood x37", "def": "WoodLog", "x": 136, "z": 131, "count": 37}],
    )

    assert sorted((item.def_name, item.label, item.count) for item in stock) == [
        ("Steel", "steel", 552),
        ("WoodLog", "wood", 37),
    ]


def test_blueprints_that_need_wood_with_wood_in_stock_are_not_no_wood(client: GameClient):
    campfire = ConstructionSite(
        id="Blueprint_Campfire1", builds="campfire", x=1, z=1,
        materials=(MaterialNeed(label="Wood", def_name="WoodLog", delivered=0, needed=20),),
    )
    snapshot = replace(
        colony(client, make_colonist("Human300")),
        construction_sites=(campfire,),
        stock=(SIMPLE_MEALS, StockItem(def_name="WoodLog", label="wood", count=37)),
    )

    assert problems_of("no_wood", snapshot) == []


def test_berry_bush_out_of_its_growth_range_is_dormant(client: GameClient):
    thing = {"id": "Plant_Berry37741", "label": "Berry bush", "def": "Plant_Berry", "x": 148, "z": 129}

    plant = read_food_plant(thing, client.call_tool("inspect_thing", {"id": "Plant_Berry37741"}))

    assert plant.dormant
    assert not plant.ready
    assert plant.not_growing_reason == "resting, out of temperature growth range"


def test_low_food_fix_marks_the_nearest_unmarked_animal_for_hunting(client: GameClient):
    hungry_colony = replace(
        colony(client, make_colonist("Human300")),
        stock=(),
        wild_animals=read_wild_animals(client.call_tool("list_wildlife", {})),
        base_center=(128, 125),
    )

    food_problem = problems_of("food_runway", hungry_colony)[0]

    assert commands_in(food_problem.fix) == [
        ("designate", {"designator": "Designator_Hunt", "id": "Muffalo46886"})
    ]
    assert "Elk46371" in food_problem.fix


def test_brawler_trait_carries_a_note_for_orders(client: GameClient):
    traits = read_traits(client.call_tool("get_pawn", {"id": "Human300", "tab": "bio"}))

    assert [(trait.label, trait.note is not None) for trait in traits] == [
        ("Pessimist", True),
        ("Brawler", True),
    ]


def test_cold_and_heat_thoughts_get_different_fixes():
    sleeper = replace(
        make_colonist("Human1"),
        thoughts=(Thought("Slept in the cold", -4), Thought("Slept in the heat", -4)),
    )
    snapshot = replace(EMPTY_SNAPSHOT, colonists=(sleeper,), stock=(SIMPLE_MEALS,), nutrition_by_def={"MealSimple": 0.9})

    fixes = {problem.summary.split(":")[0]: problem.fix for problem in problems_of("mood", snapshot)}

    assert set(fixes) == {"Slept in the cold", "Slept in the heat"}
    assert fixes["Slept in the cold"] != fixes["Slept in the heat"]


def test_contained_resources_in_an_inspect_string_become_material_needs():
    inspection = {"inspectString": "Campfire (blueprint)\nContained resources:\nWood: 5 / 20\nWork left: 40"}

    needs = read_material_needs(inspection, {"wood": "WoodLog"})

    assert needs == (MaterialNeed(label="Wood", def_name="WoodLog", delivered=5, needed=20),)


def test_a_wood_fired_generator_that_is_off_with_wood_in_stock_gets_a_refuel_fix_that_lists_the_orders():
    generator = PowerProducer(
        def_name="WoodFiredGenerator", label="wood-fired generator", count=1, producing_count=0, x=134, z=133
    )
    snapshot = replace(
        EMPTY_SNAPSHOT,
        colonists=(make_colonist("Human300"),),
        stock=(SIMPLE_MEALS, StockItem(def_name="WoodLog", label="wood", count=30)),
        nutrition_by_def={"MealSimple": 0.9},
        power_producers=(generator,),
    )

    no_fuel = problems_of("no_fuel", snapshot)

    assert len(no_fuel) == 1
    assert commands_in(no_fuel[0].fix) == [("order_pawn", {"id": "Human300", "x": 134, "z": 133})]
