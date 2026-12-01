import json
import re
from dataclasses import dataclass, replace
from pathlib import Path
from typing import Any

from rimworld_agent.client import CACHE_DIR, ToolCaller
from rimworld_agent.game_facts import ADDICTION_DRUGS
from rimworld_agent.hold import read_hold_areas
from rimworld_agent.snapshot import (
    Alert,
    Building,
    Capacity,
    Colonist,
    ConstructionSite,
    Corpse,
    DrugItem,
    FoodPlant,
    ForbiddenItem,
    FuelBuilding,
    GameSnapshot,
    Grave,
    Hediff,
    Hostile,
    MaterialNeed,
    PlantCount,
    PowerProducer,
    Room,
    StockItem,
    Thought,
    Trait,
    WildAnimal,
)

NUTRITION_CACHE = CACHE_DIR / "nutrition.json"
FOOD_PLANTS_READ_PER_KIND = 20
CONSTRUCTION_SITES_READ_LIMIT = 1000
BUILDINGS_READ_LIMIT = 2000
LOOSE_ITEMS_READ_LIMIT = 2000
CONTAINED_RESOURCE_LINE = re.compile(
    r"^(?P<label>.+?): (?P<delivered>\d+) / (?P<needed>\d+)$"
)
FUEL_LINE = re.compile(
    r"Fuel: (?P<fuel>[\d.]+) / (?P<capacity>[\d.]+)(?: \((?P<time_left>[^)]+)\))?"
)
GROWTH_RATE_LINE = re.compile(r"Growth rate: (?P<rate>\d+)%(?: \((?P<reason>[^)]+)\))?")
STACK_COUNT_SUFFIX = re.compile(r" x\d+$")
WOOD_FUELED_DEFS = {
    "Campfire",
    "TorchLamp",
    "WoodFiredGenerator",
    "FueledStove",
    "FueledSmithy",
    "Brazier",
}
TREES_NEVER_TO_CUT = {"Plant_TreeAnima", "Plant_TreeGauranlen"}
STRUCTURE_DEFS = {"Wall", "Door"}
FOOD_PLANT_DEFS = (
    "Plant_Berry",
    "Plant_Rice",
    "Plant_Potato",
    "Plant_Corn",
    "Plant_Strawberry",
    "Plant_Agave",
    "Plant_Ambrosia",
)
TRAIT_NOTES: dict[str, str] = {
    "Brawler": "guns give a mood penalty, give melee weapons only",
    "Pessimist": "mood runs about 6 lower",
    "Depressive": "mood runs about 12 lower, watch for breaks",
    "Optimist": "mood runs about 6 higher",
    "Sanguine": "mood runs about 12 higher",
    "Pyromaniac": "starts fires, keep away from fuel and give no incendiary weapons",
    "Teetotaler": "refuses drugs",
    "Chemical interest": "takes drugs on binges, lock drugs away",
    "Chemical fascination": "takes drugs on binges, lock drugs away",
    "Wimp": "goes down from little pain, keep out of melee",
    "Night owl": "works at night, set the schedule to nights",
    "Ascetic": "wants a plain room",
    "Greedy": "wants an impressive bedroom",
    "Jealous": "wants a bedroom as good as anyone's",
    "Volatile": "breaks at higher mood than others",
    "Nervous": "breaks at higher mood than others",
    "Iron-willed": "breaks only at very low mood",
    "Steadfast": "breaks only at lower mood",
    "Lazy": "works slowly",
    "Slothful": "works very slowly",
    "Cannibal": "likes eating human meat",
    "Bloodlust": "likes fights and corpses",
    "Psychopath": "feels nothing about deaths or organ harvesting",
    "Nudist": "wants no clothes",
    "Gourmand": "eats more and gets food binges",
    "Careful shooter": "aims slowly and hits more",
    "Trigger-happy": "shoots fast and misses more",
}


@dataclass(frozen=True)
class GameStatus:
    paused: bool
    dialog_open: bool
    colony_name: str


@dataclass(frozen=True)
class LooseItem:
    id: str
    label: str
    def_name: str
    count: int
    x: int
    z: int
    forbidden: bool


def read_loose_items(reply: dict[str, Any]) -> tuple[LooseItem, ...]:
    return tuple(
        LooseItem(
            id=row["id"],
            label=row["label"],
            def_name=row["def"],
            count=row.get("count") or 1,
            x=row["x"],
            z=row["z"],
            forbidden=bool(row.get("forbidden")),
        )
        for row in reply.get("items") or []
    )


def read_drafted_ids(client: ToolCaller) -> set[str]:
    things = client.call_tool("list_things", {"category": "pawn", "faction": "player"}).get("things") or []
    return {thing["id"] for thing in things if thing.get("drafted")}


def pause_if_running(client: ToolCaller) -> GameStatus:
    status = client.call_tool("get_status", {})
    paused = bool(status.get("paused"))
    if not paused:
        client.call_tool("set_speed", {"action": "pause"})
    return GameStatus(
        paused=True,
        dialog_open=bool(status.get("_dialogOpen")),
        colony_name=status.get("colonyName") or "",
    )


def nutrition_from_info_card(info_card: Any) -> float:
    if not isinstance(info_card, dict):
        return 0.0
    for group in info_card.get("stats") or []:
        for stat in group.get("stats") or []:
            if stat.get("label") == "Nutrition":
                return float(stat["value"])
    return 0.0


def read_nutrition(
    client: ToolCaller, def_names: list[str], cache_path: Path
) -> dict[str, float]:
    cached: dict[str, float] = (
        json.loads(cache_path.read_text()) if cache_path.exists() else {}
    )
    missing = [def_name for def_name in def_names if def_name not in cached]
    for def_name in missing:
        cached[def_name] = nutrition_from_info_card(
            client.call_tool("get_info_card", {"def": def_name})
        )
    if missing:
        cache_path.parent.mkdir(exist_ok=True)
        cache_path.write_text(json.dumps(cached, indent=1, sort_keys=True))
    return {def_name: cached[def_name] for def_name in def_names}


def read_thoughts(needs: dict[str, Any]) -> tuple[Thought, ...]:
    return tuple(
        Thought(label=thought["label"], mood_offset=round(thought.get("moodOffset") or 0))
        for thought in needs.get("thoughts") or []
    )


def read_traits(bio: dict[str, Any]) -> tuple[Trait, ...]:
    return tuple(
        Trait(label=trait["label"], note=TRAIT_NOTES.get(trait["label"]))
        for trait in bio.get("traits") or []
    )


def read_colonist(client: ToolCaller, listed: dict[str, Any]) -> Colonist:
    pawn = client.call_tool("get_pawn", {"id": listed["id"]})
    needs = client.call_tool("get_pawn", {"id": listed["id"], "tab": "needs"})
    bio = client.call_tool("get_pawn", {"id": listed["id"], "tab": "bio"})
    downed = bool(pawn.get("downed") or listed.get("downed"))
    health = (
        client.call_tool("get_pawn", {"id": listed["id"], "tab": "health"})
        if downed
        else {}
    )
    need_percent_by_label = {
        need["label"]: need["percent"] for need in needs.get("needs") or []
    }
    return Colonist(
        id=listed["id"],
        name=listed["name"],
        mood=listed["mood"],
        food_percent=need_percent_by_label.get("Food"),
        job=listed.get("job") or "",
        mental_state=pawn.get("mentalState") or listed.get("mentalState"),
        weapon=pawn.get("weapon"),
        downed=downed,
        x=pawn.get("x"),
        z=pawn.get("z"),
        thoughts=read_thoughts(needs),
        traits=read_traits(bio),
        low_capacities=tuple(
            Capacity(name=capacity["capacity"], percent=capacity["percent"])
            for capacity in health.get("capacities") or []
            if capacity["percent"] < 100
        ),
        hediffs=tuple(
            Hediff(label=hediff["label"], severity=hediff.get("severity") or 0.0)
            for hediff in health.get("hediffs") or []
        ),
    )


def read_rooms(room_graph: dict[str, Any]) -> tuple[Room, ...]:
    return tuple(
        Room(
            id=str(node["id"]),
            role=node.get("role") or "room",
            cell_count=node.get("cellCount") or 0,
            x=node["cell"]["x"],
            z=node["cell"]["z"],
            temperature=node["temperature"],
        )
        for node in room_graph.get("nodes") or []
        if not node.get("outdoors") and node.get("temperature") is not None
    )


def read_material_needs(inspection: dict[str, Any], def_by_label: dict[str, str]) -> tuple[MaterialNeed, ...]:
    inspect_lines = (inspection.get("inspectString") or "").splitlines()
    if "Contained resources:" not in inspect_lines:
        return ()

    needs: list[MaterialNeed] = []
    for line in inspect_lines[inspect_lines.index("Contained resources:") + 1 :]:
        match = CONTAINED_RESOURCE_LINE.match(line.strip())
        if match is None:
            break
        label = match["label"]
        needs.append(
            MaterialNeed(
                label=label,
                def_name=def_by_label.get(label.lower()),
                delivered=int(match["delivered"]),
                needed=int(match["needed"]),
            )
        )
    return tuple(needs)


def read_construction_sites(client: ToolCaller, stock: tuple[StockItem, ...]) -> tuple[ConstructionSite, ...]:
    listing = client.call_tool("list_things", {"category": "construction", "summary": False, "limit": CONSTRUCTION_SITES_READ_LIMIT, "confirm": True})
    things = listing.get("things") or []
    inspections = [client.call_tool("inspect_thing", {"id": thing["id"]}) for thing in things]

    def_by_label = {item.label.lower(): item.def_name for item in stock}
    for inspection in inspections:
        for cost in inspection.get("costList") or []:
            def_by_label[cost["label"].lower()] = cost["def"]

    return tuple(
        ConstructionSite(
            id=thing["id"],
            builds=thing.get("builds") or thing["def"],
            x=thing["x"],
            z=thing["z"],
            materials=read_material_needs(inspection, def_by_label),
        )
        for thing, inspection in zip(things, inspections)
    )


def read_stock(readout: dict[str, Any], loose_items: tuple[LooseItem, ...]) -> tuple[StockItem, ...]:
    count_by_def: dict[str, int] = {}
    label_by_def: dict[str, str] = {}
    for category in readout.get("categories") or []:
        for item in category.get("items") or []:
            count_by_def[item["defName"]] = count_by_def.get(item["defName"], 0) + item["count"]
            label_by_def[item["defName"]] = item["label"]
    for item in loose_items:
        count_by_def[item.def_name] = count_by_def.get(item.def_name, 0) + item.count
        label_by_def.setdefault(item.def_name, STACK_COUNT_SUFFIX.sub("", item.label).lower())
    return tuple(
        StockItem(def_name=def_name, label=label_by_def[def_name], count=count)
        for def_name, count in count_by_def.items()
    )


def read_drug_items(
    stock_readout: dict[str, Any], loose_items: tuple[LooseItem, ...]
) -> tuple[DrugItem, ...]:
    drug_defs = {drug for drugs in ADDICTION_DRUGS.values() for drug in drugs}
    stored = [
        DrugItem(id=None, label=item["label"], def_name=item["defName"], count=item["count"], x=None, z=None, forbidden=False)
        for category in stock_readout.get("categories") or []
        for item in category.get("items") or []
        if item["defName"] in drug_defs
    ]
    lying_around = [
        DrugItem(id=item.id, label=item.label, def_name=item.def_name, count=item.count, x=item.x, z=item.z, forbidden=item.forbidden)
        for item in loose_items
        if item.def_name in drug_defs
    ]
    return tuple(stored + lying_around)


def read_fuel(inspection: dict[str, Any]) -> tuple[float | None, float | None, str | None]:
    match = FUEL_LINE.search(inspection.get("inspectString") or "")
    if match is None:
        return None, None, None
    return float(match["fuel"]), float(match["capacity"]), match["time_left"]


def read_player_buildings(client: ToolCaller) -> tuple[Building, ...]:
    listing = client.call_tool(
        "list_things",
        {"category": "building", "faction": "player", "summary": False, "limit": BUILDINGS_READ_LIMIT, "confirm": True},
    )
    return tuple(
        Building(id=thing["id"], label=thing["label"], def_name=thing["def"], x=thing["x"], z=thing["z"])
        for thing in listing.get("things") or []
        if "construction" not in thing
    )


def read_fuel_buildings(client: ToolCaller, buildings: tuple[Building, ...]) -> tuple[FuelBuilding, ...]:
    fuel_buildings: list[FuelBuilding] = []
    for building in buildings:
        if building.def_name not in WOOD_FUELED_DEFS:
            continue
        fuel, capacity, time_left = read_fuel(client.call_tool("inspect_thing", {"id": building.id}))
        fuel_buildings.append(
            FuelBuilding(id=building.id, label=building.label, x=building.x, z=building.z, fuel=fuel, capacity=capacity, time_left=time_left)
        )
    return tuple(fuel_buildings)


def read_graves(
    client: ToolCaller, buildings: tuple[Building, ...], construction_sites: tuple[ConstructionSite, ...]
) -> tuple[Grave, ...]:
    built: list[Grave] = []
    for building in buildings:
        if building.def_name != "Grave":
            continue
        inspect_string = client.call_tool("inspect_thing", {"id": building.id}).get("inspectString") or ""
        contents = [line.removeprefix("Contains: ") for line in inspect_string.splitlines() if line.startswith("Contains: ")]
        built.append(Grave(id=building.id, x=building.x, z=building.z, stage="built", occupant=contents[0] if contents else None))
    planned = [
        Grave(id=site.id, x=site.x, z=site.z, stage="frame" if site.id.startswith("Frame_") else "blueprint", occupant=None)
        for site in construction_sites
        if site.builds == "grave"
    ]
    return tuple(built + planned)


def read_corpses(client: ToolCaller, colony_name: str) -> tuple[Corpse, ...]:
    listing = client.call_tool(
        "list_things", {"category": "item", "defName": "Corpse_Human", "summary": False}
    )
    corpses: list[Corpse] = []
    for thing in listing.get("things") or []:
        inspect_string = client.call_tool("inspect_thing", {"id": thing["id"]}).get("inspectString") or ""
        faction_lines = [line for line in inspect_string.splitlines() if line.startswith("Faction:")]
        colonist = bool(colony_name) and any(colony_name in line for line in faction_lines)
        corpses.append(Corpse(id=thing["id"], label=thing["label"], x=thing["x"], z=thing["z"], colonist=colonist))
    return tuple(corpses)


def read_food_plant(thing: dict[str, Any], inspection: dict[str, Any]) -> FoodPlant:
    inspect_string = inspection.get("inspectString") or ""
    growth_rate = GROWTH_RATE_LINE.search(inspect_string)
    return FoodPlant(
        id=thing["id"],
        label=thing["label"],
        x=thing["x"],
        z=thing["z"],
        ready=bool(inspection.get("harvestable")) or "Ready to harvest" in inspect_string,
        growth_rate_percent=None if growth_rate is None else int(growth_rate["rate"]),
        not_growing_reason=None if growth_rate is None else growth_rate["reason"],
    )


def read_plants(
    client: ToolCaller, base_center: tuple[int, int] | None
) -> tuple[tuple[PlantCount, ...], tuple[FoodPlant, ...]]:
    summary = client.call_tool("list_things", {"category": "plant", "summary": True})
    groups = summary.get("groups") or []
    trees = tuple(
        PlantCount(def_name=group["def"], label=group["label"], count=group["count"])
        for group in groups
        if group["def"].startswith("Plant_Tree") and group["def"] not in TREES_NEVER_TO_CUT
    )
    anchor = {} if base_center is None else {"nearX": base_center[0], "nearZ": base_center[1]}
    food_plants: list[FoodPlant] = []
    for def_name in FOOD_PLANT_DEFS:
        if not any(group["def"] == def_name for group in groups):
            continue
        listing = client.call_tool(
            "list_things",
            {"category": "plant", "defName": def_name, "summary": False, "limit": FOOD_PLANTS_READ_PER_KIND, **anchor},
        )
        for thing in listing.get("things") or []:
            food_plants.append(read_food_plant(thing, client.call_tool("inspect_thing", {"id": thing["id"]})))
    return trees, tuple(food_plants)


def read_wild_animals(wildlife: dict[str, Any]) -> tuple[WildAnimal, ...]:
    return tuple(
        WildAnimal(
            id=animal["id"],
            kind=animal["kind"],
            x=animal["x"],
            z=animal["z"],
            marked_for_hunt=bool(animal.get("markedForHunt")),
            revenge_percent=animal.get("revengeOnHarmPercent") or 0,
            manhunter=bool(animal.get("mentalState")),
        )
        for animal in wildlife.get("animals") or []
    )


def center_of(positions: list[tuple[int, int]]) -> tuple[int, int] | None:
    if not positions:
        return None
    return (
        round(sum(x for x, _ in positions) / len(positions)),
        round(sum(z for _, z in positions) / len(positions)),
    )


def read_game(
    client: ToolCaller, nutrition_cache: Path = NUTRITION_CACHE
) -> GameSnapshot:
    status = pause_if_running(client)
    conditions = client.call_tool("get_conditions", {})
    listed_colonists = client.call_tool("list_colonists", {}).get("colonists") or []
    colonists = tuple(read_colonist(client, listed) for listed in listed_colonists)
    rooms = read_rooms(client.call_tool("room_graph", {}))

    readout = client.call_tool("get_resource_readout", {})
    loose_items = read_loose_items(
        client.call_tool("list_unmanaged_items", {"limit": LOOSE_ITEMS_READ_LIMIT, "confirm": True})
    )
    stock = read_stock(readout, tuple(item for item in loose_items if not item.forbidden))
    construction_sites = read_construction_sites(client, stock)

    forbidden_items = tuple(
        ForbiddenItem(id=item.id, label=item.label, def_name=item.def_name, x=item.x, z=item.z)
        for item in loose_items
        if item.forbidden
    )

    nutrition_defs = sorted(
        {item.def_name for item in stock} | {item.def_name for item in forbidden_items}
    )
    nutrition_by_def = read_nutrition(client, nutrition_defs, nutrition_cache)

    power_grids = client.call_tool("list_power_grids", {})
    power_producers = tuple(
        PowerProducer(
            def_name=producer["def"],
            label=producer["label"],
            count=producer.get("count") or 1,
            producing_count=producer.get("producingCount") or 0,
            x=producer["samplePos"]["x"],
            z=producer["samplePos"]["z"],
        )
        for net in power_grids.get("nets") or []
        for producer in net.get("producers") or []
    )

    alerts = tuple(
        Alert(
            label=alert["label"],
            priority=alert["priority"],
            explanation=alert.get("explanation") or "",
        )
        for alert in client.call_tool("get_alerts", {}).get("activeAlerts") or []
    )

    hostile_listing = client.call_tool(
        "list_things", {"category": "pawn", "faction": "hostile", "summary": False}
    )
    hostiles = tuple(
        Hostile(id=thing["id"], label=thing["label"])
        for thing in hostile_listing.get("things") or []
    )

    hold_areas: frozenset[str] = frozenset()
    if hostiles:
        drafted_ids = read_drafted_ids(client)
        colonists = tuple(
            replace(colonist, drafted=colonist.id in drafted_ids) for colonist in colonists
        )
        hold_areas = frozenset(
            label for label, cells in read_hold_areas(client).items() if cells > 0
        )

    buildings = read_player_buildings(client)
    base_center = center_of(
        [(building.x, building.z) for building in buildings]
        or [(colonist.x, colonist.z) for colonist in colonists if colonist.x is not None and colonist.z is not None]
    )
    trees, food_plants = read_plants(client, base_center)

    return GameSnapshot(
        paused=status.paused,
        dialog_open=status.dialog_open,
        date=conditions.get("date") or "unknown date",
        hour=conditions.get("hour") or 0,
        outdoor_temperature=(conditions.get("temperature") or {}).get("outdoorC")
        or 0.0,
        colonists=colonists,
        rooms=rooms,
        hostiles=hostiles,
        construction_sites=construction_sites,
        stock=stock,
        nutrition_by_def=nutrition_by_def,
        forbidden_items=forbidden_items,
        power_producers=power_producers,
        alerts=alerts,
        corpses=read_corpses(client, status.colony_name),
        graves=read_graves(client, buildings, construction_sites),
        fuel_buildings=read_fuel_buildings(client, buildings),
        wooden_buildings=tuple(
            building
            for building in buildings
            if building.label.startswith("Wooden") and building.def_name not in STRUCTURE_DEFS
        ),
        trees=trees,
        food_plants=food_plants,
        wild_animals=read_wild_animals(client.call_tool("list_wildlife", {})),
        drug_items=read_drug_items(readout, loose_items),
        base_center=base_center,
        hold_areas=hold_areas,
    )
