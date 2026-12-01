import json
import math
import re
from dataclasses import dataclass, replace
from pathlib import Path
from typing import Any, Protocol

from rimworld_agent.client import CACHE_DIR, DEFAULT_TIMEOUT_SECONDS, GameServerError

NUTRITION_CACHE = CACHE_DIR / "nutrition.json"
NUTRITION_PER_COLONIST_PER_DAY = 1.6
SAFE_FOOD_DAYS = 5
BREAK_RISK_MOOD = 20
LONGEST_WAIT_SECONDS = 90
OLDEST_WAIT_CAP_SECONDS = 600
FEEDING_NEEDED_FOOD_PERCENT = 40
MOOD_PROBLEM_COUNT = 3
SHOWN_THOUGHT_COUNT = 5
FOOD_PLANTS_READ_PER_KIND = 20
HOLD_AREA_PREFIX = "hold-"

PROBLEM_RANKS: dict[str, int] = {
    "hostiles": 1,
    "no_hold_area": 1,
    "downed": 1,
    "mental_break": 1,
    "food_runway": 2,
    "cold_room": 3,
    "no_fuel": 3,
    "no_wood": 3,
    "break_risk": 4,
    "mood": 4,
    "unburied": 4,
    "forbidden_useful": 5,
    "missing_materials": 6,
    "alert": 7,
}
PROBLEM_ORDER = list(PROBLEM_RANKS)

ALERT_KINDS: dict[str, str] = {
    "Low food": "food_runway",
    "Starvation": "food_runway",
    "Minor break risk": "break_risk",
    "Major break risk": "break_risk",
    "Extreme break risk": "break_risk",
}

FUEL_BY_GENERATOR: dict[str, str] = {
    "WoodFiredGenerator": "WoodLog",
    "ChemfuelPoweredGenerator": "Chemfuel",
}

CONTAINED_RESOURCE_LINE = re.compile(
    r"^(?P<label>.+?): (?P<delivered>\d+) / (?P<needed>\d+)$"
)
FUEL_LINE = re.compile(
    r"Fuel: (?P<fuel>[\d.]+) / (?P<capacity>[\d.]+)(?: \((?P<time_left>[^)]+)\))?"
)
GROWTH_RATE_LINE = re.compile(r"Growth rate: (?P<rate>\d+)%(?: \((?P<reason>[^)]+)\))?")
STACK_COUNT_SUFFIX = re.compile(r" x\d+$")

WOOD = "WoodLog"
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

ADDICTION_DRUGS: dict[str, tuple[str, ...]] = {
    "go-juice": ("GoJuice",),
    "psychite": ("Yayo", "Flake", "PsychiteTea"),
    "alcohol": ("Beer",),
    "wake-up": ("WakeUp",),
    "smokeleaf": ("SmokeleafJoint",),
    "luciferium": ("Luciferium",),
}


@dataclass(frozen=True)
class MoodFix:
    pattern: str
    fix: str
    covered_by: str | None = None


MOOD_FIXES: tuple[MoodFix, ...] = (
    MoodFix(
        r"left unburied",
        "Bury the dead colonist in a grave.",
        covered_by="unburied",
    ),
    MoodFix(
        r"observed .*corpse",
        "Bury the corpse, or haul it to a dumping zone away from where colonists walk.",
    ),
    MoodFix(
        r"ate (raw food|corpse|raw)",
        "Cook meals. Add a simple meal bill at a stove or campfire (see `uv run rw tools add_bill`) and keep the cook working.",
    ),
    MoodFix(
        r"ate without (a )?table",
        "Build a table and a chair in the room where colonists eat.",
    ),
    MoodFix(
        r"awful|unsightly|dull environment|disgusting|ugly",
        "Clean the filth in the room, then add a floor and decorations. Dirt and bare rooms cause it.",
    ),
    MoodFix(
        r"slept in the cold|freezing|too cold|hypotherm",
        "Warm the room where they sleep. Fuel the campfire, finish the heater, or close the room.",
    ),
    MoodFix(
        r"slept in the heat|too hot|heatstroke",
        "Cool the room where they sleep. A campfire in a small room overheats it, so move the campfire out or let it burn down, and open the door.",
    ),
    MoodFix(
        r"recreation|joy",
        "Give them something to do for fun, such as a horseshoes pin, and recreation hours in the schedule.",
    ),
    MoodFix(
        r"withdrawal",
        "Give them the drug they crave. Allow the drug item, then queue the Administer surgery: list it with `uv run rw call list_surgeries '{\"id\": \"PAWN_ID\"}'`.",
    ),
    MoodFix(
        r"ranged weapon|brawler",
        "A brawler carries a gun. Swap it for a melee weapon.",
    ),
    MoodFix(r"slept on (the )?ground", "Build a bed for them."),
    MoodFix(r"slept outside", "Give them a bed in a room with a roof."),
    MoodFix(r"slept in barracks", "Build them a private bedroom."),
    MoodFix(
        r"hungry|malnourish|starving",
        "Feed them. Put meals where they can reach them. A downed colonist needs another colonist to feed them.",
    ),
    MoodFix(r"naked", "Put clothes on them."),
    MoodFix(r"cabin fever", "Let them spend time outside."),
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


class ToolCaller(Protocol):
    def call_tool(
        self,
        name: str,
        args: dict[str, Any],
        timeout_seconds: float = DEFAULT_TIMEOUT_SECONDS,
    ) -> Any: ...


@dataclass(frozen=True)
class Thought:
    label: str
    mood_offset: int


@dataclass(frozen=True)
class Trait:
    label: str
    note: str | None


@dataclass(frozen=True)
class Capacity:
    name: str
    percent: int


@dataclass(frozen=True)
class Hediff:
    label: str
    severity: float


@dataclass(frozen=True)
class Colonist:
    id: str
    name: str
    mood: int
    food_percent: int | None
    job: str
    mental_state: str | None
    weapon: str | None
    downed: bool
    x: int | None
    z: int | None
    thoughts: tuple[Thought, ...] = ()
    traits: tuple[Trait, ...] = ()
    low_capacities: tuple[Capacity, ...] = ()
    hediffs: tuple[Hediff, ...] = ()
    drafted: bool = False

    @property
    def negative_thoughts(self) -> list[Thought]:
        return sorted(
            (thought for thought in self.thoughts if thought.mood_offset < 0),
            key=lambda thought: thought.mood_offset,
        )

    @property
    def can_take_orders(self) -> bool:
        return not self.downed and self.mental_state is None


@dataclass(frozen=True)
class Room:
    id: str
    role: str
    cell_count: int
    x: int
    z: int
    temperature: float


@dataclass(frozen=True)
class Hostile:
    id: str
    label: str


@dataclass(frozen=True)
class MaterialNeed:
    label: str
    def_name: str | None
    delivered: int
    needed: int


@dataclass(frozen=True)
class ConstructionSite:
    id: str
    builds: str
    x: int
    z: int
    materials: tuple[MaterialNeed, ...]


@dataclass(frozen=True)
class StockItem:
    def_name: str
    label: str
    count: int


@dataclass(frozen=True)
class ForbiddenItem:
    id: str
    label: str
    def_name: str
    x: int
    z: int


@dataclass(frozen=True)
class PowerProducer:
    def_name: str
    label: str
    count: int
    producing_count: int
    x: int
    z: int


@dataclass(frozen=True)
class Alert:
    label: str
    priority: str
    explanation: str


@dataclass(frozen=True)
class Corpse:
    id: str
    label: str
    x: int
    z: int
    colonist: bool


@dataclass(frozen=True)
class Grave:
    id: str
    x: int
    z: int
    stage: str
    occupant: str | None


@dataclass(frozen=True)
class FuelBuilding:
    id: str
    label: str
    x: int
    z: int
    fuel: float | None
    capacity: float | None
    time_left: str | None


@dataclass(frozen=True)
class Building:
    id: str
    label: str
    def_name: str
    x: int
    z: int


@dataclass(frozen=True)
class PlantCount:
    def_name: str
    label: str
    count: int


@dataclass(frozen=True)
class FoodPlant:
    id: str
    label: str
    x: int
    z: int
    growth_percent: int
    ready: bool
    growth_rate_percent: int | None
    not_growing_reason: str | None

    @property
    def dormant(self) -> bool:
        return not self.ready and self.growth_rate_percent == 0


@dataclass(frozen=True)
class WildAnimal:
    id: str
    kind: str
    x: int
    z: int
    marked_for_hunt: bool
    revenge_percent: int
    manhunter: bool


@dataclass(frozen=True)
class DrugItem:
    id: str | None
    label: str
    def_name: str
    count: int
    x: int | None
    z: int | None
    forbidden: bool


@dataclass(frozen=True)
class GameSnapshot:
    paused: bool
    dialog_open: bool
    date: str
    hour: int
    outdoor_temperature: float
    colonists: tuple[Colonist, ...]
    rooms: tuple[Room, ...]
    hostiles: tuple[Hostile, ...]
    construction_sites: tuple[ConstructionSite, ...]
    stock: tuple[StockItem, ...]
    nutrition_by_def: dict[str, float]
    forbidden_items: tuple[ForbiddenItem, ...]
    power_producers: tuple[PowerProducer, ...]
    alerts: tuple[Alert, ...]
    corpses: tuple[Corpse, ...] = ()
    graves: tuple[Grave, ...] = ()
    fuel_buildings: tuple[FuelBuilding, ...] = ()
    wooden_buildings: tuple[Building, ...] = ()
    trees: tuple[PlantCount, ...] = ()
    food_plants: tuple[FoodPlant, ...] = ()
    wild_animals: tuple[WildAnimal, ...] = ()
    drug_items: tuple[DrugItem, ...] = ()
    base_center: tuple[int, int] | None = None
    hold_areas: frozenset[str] = frozenset()


@dataclass(frozen=True)
class Problem:
    rank: int
    kind: str
    summary: str
    fix: str


@dataclass(frozen=True)
class MaterialShortfall:
    material: str
    needed: int
    have: int
    sites: dict[str, int]


def make_problem(kind: str, summary: str, fix: str) -> Problem:
    return Problem(rank=PROBLEM_RANKS[kind], kind=kind, summary=summary, fix=fix)


def rw_call(tool: str, args: dict[str, Any]) -> str:
    return f"uv run rw call {tool} '{json.dumps(args)}'"


def hold_area_label(pawn_id: str) -> str:
    return f"{HOLD_AREA_PREFIX}{pawn_id}"


def read_hold_areas(client: ToolCaller) -> dict[str, int]:
    areas = client.call_tool("manage_area", {"op": "list"}).get("areas") or []
    return {
        area["label"]: area.get("cells") or 0
        for area in areas
        if area["label"].startswith(HOLD_AREA_PREFIX)
    }


def read_drafted_ids(client: ToolCaller) -> set[str]:
    things = client.call_tool("list_things", {"category": "pawn", "faction": "player"}).get("things") or []
    return {thing["id"] for thing in things if thing.get("drafted")}


def pause_if_running(client: ToolCaller) -> dict[str, Any]:
    status = client.call_tool("get_status", {})
    if not status.get("paused"):
        client.call_tool("set_speed", {"action": "pause"})
        status = {**status, "paused": True}
    return status


class WaitAlreadyRunning(GameServerError):
    def __init__(self) -> None:
        super().__init__(
            "The game is still running an earlier wait, so it refused this one. "
            "This happens when a `rw wait` is stopped before it ends, for example by a command timeout: "
            "the game keeps the old wait open and refuses every new one until it ends. "
            "Nothing ran and no game time passed. There are two ways out. "
            "1) Let game time run until the old wait reaches its game-hour limit: someone unpauses the game, or you run `uv run rw call set_speed '{\"action\": \"normal\"}'` and then `uv run rw state` to pause again. "
            f"2) Wait in real time for its time limit, which ends it at most {OLDEST_WAIT_CAP_SECONDS} seconds after it started. "
            "Then run `uv run rw wait` again. Never stop a running `rw wait`."
        )


def is_stale_wait_error(text: str) -> bool:
    return "wait is already in progress" in text.lower()


def wait_game_hours(
    client: ToolCaller, hours: float, max_seconds: int = LONGEST_WAIT_SECONDS
) -> Any:
    try:
        result = client.call_tool(
            "wait_for_event",
            {"maxGameHours": hours, "maxSeconds": max_seconds, "pause": "always"},
            timeout_seconds=max_seconds + 15,
        )
    except GameServerError as error:
        if is_stale_wait_error(str(error)):
            raise WaitAlreadyRunning() from error
        raise
    return result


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
    listing = client.call_tool("list_things", {"category": "construction", "summary": False, "limit": 1000, "confirm": True})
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


def read_stock(readout: dict[str, Any], loose_rows: list[dict[str, Any]]) -> tuple[StockItem, ...]:
    count_by_def: dict[str, int] = {}
    label_by_def: dict[str, str] = {}
    for category in readout.get("categories") or []:
        for item in category.get("items") or []:
            count_by_def[item["defName"]] = count_by_def.get(item["defName"], 0) + item["count"]
            label_by_def[item["defName"]] = item["label"]
    for row in loose_rows:
        count_by_def[row["def"]] = count_by_def.get(row["def"], 0) + (row.get("count") or 1)
        label_by_def.setdefault(row["def"], STACK_COUNT_SUFFIX.sub("", row["label"]).lower())
    return tuple(
        StockItem(def_name=def_name, label=label_by_def[def_name], count=count)
        for def_name, count in count_by_def.items()
    )


def read_drug_items(
    stock_readout: dict[str, Any], unmanaged_rows: list[dict[str, Any]]
) -> tuple[DrugItem, ...]:
    drug_defs = {drug for drugs in ADDICTION_DRUGS.values() for drug in drugs}
    stored = [
        DrugItem(id=None, label=item["label"], def_name=item["defName"], count=item["count"], x=None, z=None, forbidden=False)
        for category in stock_readout.get("categories") or []
        for item in category.get("items") or []
        if item["defName"] in drug_defs
    ]
    lying_around = [
        DrugItem(id=row["id"], label=row["label"], def_name=row["def"], count=row.get("count") or 1, x=row["x"], z=row["z"], forbidden=bool(row.get("forbidden")))
        for row in unmanaged_rows
        if row["def"] in drug_defs
    ]
    return tuple(stored + lying_around)


def read_fuel(inspection: dict[str, Any]) -> tuple[float | None, float | None, str | None]:
    match = FUEL_LINE.search(inspection.get("inspectString") or "")
    if match is None:
        return None, None, None
    return float(match["fuel"]), float(match["capacity"]), match["time_left"]


def read_player_buildings(client: ToolCaller) -> list[dict[str, Any]]:
    listing = client.call_tool(
        "list_things",
        {"category": "building", "faction": "player", "summary": False, "limit": 2000, "confirm": True},
    )
    return [thing for thing in listing.get("things") or [] if "construction" not in thing]


def read_fuel_buildings(client: ToolCaller, buildings: list[dict[str, Any]]) -> tuple[FuelBuilding, ...]:
    fuel_buildings: list[FuelBuilding] = []
    for building in buildings:
        if building["def"] not in WOOD_FUELED_DEFS:
            continue
        fuel, capacity, time_left = read_fuel(client.call_tool("inspect_thing", {"id": building["id"]}))
        fuel_buildings.append(
            FuelBuilding(id=building["id"], label=building["label"], x=building["x"], z=building["z"], fuel=fuel, capacity=capacity, time_left=time_left)
        )
    return tuple(fuel_buildings)


def read_graves(
    client: ToolCaller, buildings: list[dict[str, Any]], construction_sites: tuple[ConstructionSite, ...]
) -> tuple[Grave, ...]:
    built: list[Grave] = []
    for building in buildings:
        if building["def"] != "Grave":
            continue
        inspect_string = client.call_tool("inspect_thing", {"id": building["id"]}).get("inspectString") or ""
        contents = [line.removeprefix("Contains: ") for line in inspect_string.splitlines() if line.startswith("Contains: ")]
        built.append(Grave(id=building["id"], x=building["x"], z=building["z"], stage="built", occupant=contents[0] if contents else None))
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
        growth_percent=round(inspection.get("growth") or 0),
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
    unmanaged_rows = client.call_tool(
        "list_unmanaged_items", {"limit": 2000, "confirm": True}
    ).get("items") or []
    stock = read_stock(readout, [row for row in unmanaged_rows if not row.get("forbidden")])
    construction_sites = read_construction_sites(client, stock)

    forbidden_items = tuple(
        ForbiddenItem(
            id=item["id"],
            label=item["label"],
            def_name=item["def"],
            x=item["x"],
            z=item["z"],
        )
        for item in unmanaged_rows
        if item.get("forbidden")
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
        [(building["x"], building["z"]) for building in buildings]
        or [(colonist.x, colonist.z) for colonist in colonists if colonist.x is not None and colonist.z is not None]
    )
    trees, food_plants = read_plants(client, base_center)

    return GameSnapshot(
        paused=bool(status.get("paused")),
        dialog_open=bool(status.get("_dialogOpen")),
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
        corpses=read_corpses(client, status.get("colonyName") or ""),
        graves=read_graves(client, buildings, construction_sites),
        fuel_buildings=read_fuel_buildings(client, buildings),
        wooden_buildings=tuple(
            Building(id=building["id"], label=building["label"], def_name=building["def"], x=building["x"], z=building["z"])
            for building in buildings
            if building["label"].startswith("Wooden") and building["def"] not in STRUCTURE_DEFS
        ),
        trees=trees,
        food_plants=food_plants,
        wild_animals=read_wild_animals(client.call_tool("list_wildlife", {})),
        drug_items=read_drug_items(readout, unmanaged_rows),
        base_center=base_center,
        hold_areas=hold_areas,
    )


def colonists_who_can_act(snapshot: GameSnapshot) -> list[Colonist]:
    return [colonist for colonist in snapshot.colonists if colonist.can_take_orders]


def find_hostile_problems(snapshot: GameSnapshot) -> list[Problem]:
    if not snapshot.hostiles:
        return []
    fighters = colonists_who_can_act(snapshot)
    labels = ", ".join(hostile.label for hostile in snapshot.hostiles)
    if fighters:
        fix = rw_call(
            "draft",
            {"action": "draft", "ids": ",".join(colonist.id for colonist in fighters)},
        )
    else:
        fix = "Nobody can fight. Keep everyone indoors behind closed doors."
    return [
        make_problem(
            "hostiles", f"{len(snapshot.hostiles)} hostiles on the map: {labels}.", fix
        )
    ]


def find_hold_problems(snapshot: GameSnapshot) -> list[Problem]:
    if not snapshot.hostiles:
        return []
    problems: list[Problem] = []
    for colonist in colonists_who_can_act(snapshot):
        if colonist.drafted or hold_area_label(colonist.id) in snapshot.hold_areas:
            continue
        problems.append(
            make_problem(
                "no_hold_area",
                f"{colonist.name} ({colonist.id}) is undrafted with no hold area while hostiles are on the map. An undrafted colonist keeps working and can walk into the fight.",
                f"Draft them with {rw_call('draft', {'action': 'draft', 'ids': colonist.id})}. Or keep them in a room. Look at the walls with `uv run rw map {colonist.x} {colonist.z}`, then run `uv run rw hold {colonist.id} minX minZ maxX maxZ` with a rectangle inside the room. rw hold also sets their hostility response to Flee. `uv run rw why {colonist.id}` shows what drives their job.",
            )
        )
    return problems


def rw_order(pawn_id: str, target_id: str, text: str) -> str:
    return f'uv run rw order {pawn_id} {target_id} "{text}"'


def describe_thoughts(thoughts: list[Thought]) -> str:
    return ", ".join(f"{thought.mood_offset} {thought.label}" for thought in thoughts)


def downed_reason(colonist: Colonist) -> str:
    capacities = [f"{capacity.name} {capacity.percent}%" for capacity in colonist.low_capacities]
    hediffs = [hediff.label for hediff in colonist.hediffs]
    if not capacities and not hediffs:
        return ""
    return " Why: " + "; ".join(part for part in (", ".join(capacities), ", ".join(hediffs)) if part) + "."


def describe_drug_item(item: DrugItem) -> str:
    if item.x is None:
        return f"{item.label} x{item.count} in storage"
    forbidden = ", forbidden" if item.forbidden else ""
    return f"{item.label} ({item.id}) at ({item.x}, {item.z}){forbidden}"


def withdrawal_cures(snapshot: GameSnapshot, colonist: Colonist) -> list[str]:
    cures: list[str] = []
    for hediff in colonist.hediffs:
        label = hediff.label.lower()
        if "withdrawal" not in label:
            continue
        for drug_name, drug_defs in ADDICTION_DRUGS.items():
            if f"{drug_name} addiction" not in label:
                continue
            items = [item for item in snapshot.drug_items if item.def_name in drug_defs]
            if not items:
                cures.append(
                    f"The {drug_name} withdrawal has no cure on the map: there is no {drug_name} item. Buy it from a trader. The withdrawal fades by itself over days."
                )
                continue
            allow_steps = [
                f"allow it with {rw_call('do_thing_action', {'id': item.id, 'label': 'Allow'})}, then "
                for item in items
                if item.forbidden
            ][:1]
            surgery = rw_call("add_surgery", {"id": colonist.id, "recipe": f"Administer_{items[0].def_name}"})
            cures.append(
                f"Cure the {drug_name} withdrawal with {', '.join(describe_drug_item(item) for item in items)}: {''.join(allow_steps)}queue {surgery}. A doctor brings the drug to them."
            )
    return cures


def downed_fix(snapshot: GameSnapshot, colonist: Colonist, helper: Colonist | None) -> str:
    steps = withdrawal_cures(snapshot, colonist)
    hungry = colonist.food_percent is not None and colonist.food_percent < FEEDING_NEEDED_FOOD_PERCENT
    if hungry and helper is not None:
        steps.append(
            f"Food is {colonist.food_percent}%. A downed colonist cannot eat alone and needs someone to feed them: {rw_order(helper.id, colonist.id, 'feed')}."
        )
    elif hungry:
        steps.append(f"Food is {colonist.food_percent}%. They need someone to feed them, and nobody can.")
    if helper is not None:
        steps.append(
            f"If they are not in a bed, have {helper.name} carry them to one: {rw_order(helper.id, colonist.id, 'rescue')}."
        )
    else:
        steps.append("Nobody can carry them. Make a bed reachable and keep the area warm.")
    return " ".join(steps)


def find_colonist_problems(snapshot: GameSnapshot) -> list[Problem]:
    helpers = colonists_who_can_act(snapshot)
    problems: list[Problem] = []
    for colonist in snapshot.colonists:
        if colonist.downed:
            other_helpers = [helper for helper in helpers if helper.id != colonist.id]
            problems.append(
                make_problem(
                    "downed",
                    f"{colonist.name} ({colonist.id}) is downed at ({colonist.x}, {colonist.z}).{downed_reason(colonist)}",
                    downed_fix(snapshot, colonist, other_helpers[0] if other_helpers else None),
                )
            )
        elif colonist.mental_state is not None:
            problems.append(
                make_problem(
                    "mental_break",
                    f"{colonist.name} ({colonist.id}) is in a mental break: {colonist.mental_state}.",
                    "Wait it out. If the break is violent, draft the others and move them away.",
                )
            )
        elif colonist.mood <= BREAK_RISK_MOOD:
            worst = colonist.negative_thoughts[:3]
            needs_call = rw_call("get_pawn", {"id": colonist.id, "tab": "needs"})
            reason = f"The worst thoughts: {describe_thoughts(worst)}. The mood problems say how to fix them." if worst else f"See the thoughts with {needs_call}."
            problems.append(
                make_problem(
                    "break_risk",
                    f"{colonist.name} ({colonist.id}) has mood {colonist.mood}, close to a mental break.",
                    f"{reason} Fix the largest one you can. Drafting them stops a break while you fix it.",
                )
            )
    return problems


def mood_fix_for(label: str) -> MoodFix | None:
    for mood_fix in MOOD_FIXES:
        if re.search(mood_fix.pattern, label, re.IGNORECASE):
            return mood_fix
    return None


def find_mood_problems(snapshot: GameSnapshot, kinds_found: set[str]) -> list[Problem]:
    sufferers_by_label: dict[str, list[tuple[Colonist, int]]] = {}
    fix_by_label: dict[str, MoodFix] = {}
    for colonist in snapshot.colonists:
        for thought in colonist.negative_thoughts:
            mood_fix = mood_fix_for(thought.label)
            if mood_fix is None or mood_fix.covered_by in kinds_found:
                continue
            fix_by_label[thought.label] = mood_fix
            sufferers_by_label.setdefault(thought.label, []).append((colonist, thought.mood_offset))

    def total_offset(label: str) -> int:
        return sum(offset for _, offset in sufferers_by_label[label])

    worst_labels = sorted(sufferers_by_label, key=total_offset)[:MOOD_PROBLEM_COUNT]
    return [
        make_problem(
            "mood",
            f"{label}: "
            + ", ".join(f"{colonist.name} ({colonist.id}) {offset}" for colonist, offset in sufferers_by_label[label])
            + ".",
            fix_by_label[label].fix,
        )
        for label in worst_labels
    ]


def find_unburied_problems(snapshot: GameSnapshot) -> list[Problem]:
    free_graves = [grave for grave in snapshot.graves if grave.stage == "built" and grave.occupant is None]
    planned_graves = [grave for grave in snapshot.graves if grave.stage != "built"]
    graves_in_order: list[Grave | None] = [*free_graves, *planned_graves]
    helpers = colonists_who_can_act(snapshot)
    problems: list[Problem] = []
    for number, corpse in enumerate(corpse for corpse in snapshot.corpses if corpse.colonist):
        grave = graves_in_order[number] if number < len(graves_in_order) else None
        if grave is not None and grave.stage == "built":
            order_hint = (
                f" To order it now, list the options with {rw_call('order_pawn', {'id': helpers[0].id, 'targetId': corpse.id})} and run one with `uv run rw order`."
                if helpers
                else ""
            )
            fix = f"The grave {grave.id} at ({grave.x}, {grave.z}) is free. A colonist with Hauling work carries the corpse there.{order_hint}"
        elif grave is not None:
            fix = f"No free grave. Build the grave {grave.stage} {grave.id} at ({grave.x}, {grave.z}) first. A grave needs only construction work, no materials. Then a hauler buries the corpse."
        else:
            fix = f"No free grave and no grave blueprint. Place a grave on an open cell near the base with {rw_call('build', {'def': 'Grave', 'x': 0, 'z': 0})}, using that cell's x and z, then build it."
        problems.append(
            make_problem(
                "unburied",
                f"{corpse.label} lies unburied at ({corpse.x}, {corpse.z}). Every colonist loses mood until the body is in a grave.",
                fix,
            )
        )
    return problems


def food_days(snapshot: GameSnapshot) -> float:
    total_nutrition = sum(
        item.count * snapshot.nutrition_by_def.get(item.def_name, 0.0)
        for item in snapshot.stock
    )
    return total_nutrition / (len(snapshot.colonists) * NUTRITION_PER_COLONIST_PER_DAY)


def distance_from_base(snapshot: GameSnapshot, x: int, z: int) -> int | None:
    if snapshot.base_center is None:
        return None
    return round(math.dist(snapshot.base_center, (x, z)))


def plural(label: str) -> str:
    return label + ("es" if label.endswith(("sh", "ch", "s")) else "s")


def describe_food_plants(snapshot: GameSnapshot) -> list[str]:
    lines: list[str] = []
    labels = sorted({plant.label for plant in snapshot.food_plants})
    for label in labels:
        plants = [plant for plant in snapshot.food_plants if plant.label == label]
        ready = [plant for plant in plants if plant.ready]
        dormant = [plant for plant in plants if plant.dormant]
        name = plural(label.lower())
        line = f"{len(plants)} {name}: {len(ready)} ready to harvest, {len(dormant)} dormant"
        if dormant and len(dormant) == len(plants):
            reasons = sorted({plant.not_growing_reason for plant in dormant if plant.not_growing_reason})
            because = f" ({', '.join(reasons)})" if reasons else ""
            line += f". The {name} are dormant{because}: they give no food until they grow again"
        lines.append(line)
    return lines


def find_food_problems(snapshot: GameSnapshot) -> list[Problem]:
    if not snapshot.colonists:
        return []
    days = food_days(snapshot)
    if days >= SAFE_FOOD_DAYS:
        return []

    steps = ["Get food now."]
    if any(snapshot.nutrition_by_def.get(item.def_name, 0.0) > 0 for item in snapshot.forbidden_items):
        steps.append("Allow the forbidden food listed below.")
    huntable = [animal for animal in snapshot.wild_animals if not animal.manhunter]
    marked = [animal for animal in huntable if animal.marked_for_hunt]
    unmarked = sorted(
        (animal for animal in huntable if not animal.marked_for_hunt),
        key=lambda animal: distance_from_base(snapshot, animal.x, animal.z) or 0,
    )
    if marked:
        steps.append(
            "Marked for hunting: "
            + ", ".join(f"{animal.kind} {animal.id} ({distance_from_base(snapshot, animal.x, animal.z)} cells away)" for animal in marked)
            + ". Butcher each kill at once, because raw meat rots in days."
        )
    if unmarked:
        nearest = unmarked[0]
        steps.append(
            f"Mark an animal for hunting. Bigger animals give more meat, and Food sources lists them all. The nearest is a {nearest.kind} ({distance_from_base(snapshot, nearest.x, nearest.z)} cells away, {nearest.revenge_percent}% chance it fights back): {rw_call('designate', {'designator': 'Designator_Hunt', 'id': nearest.id})}."
        )
    ripe = [plant for plant in snapshot.food_plants if plant.ready]
    if ripe:
        steps.append(f"Harvest the {len(ripe)} ripe food plants listed in Food sources.")
    steps += [line + "." for line in describe_food_plants(snapshot) if "are dormant" in line]
    if not huntable and not ripe:
        steps.append("Nothing to hunt or harvest. Buy food from a trader.")
    return [
        make_problem(
            "food_runway",
            f"Food lasts {days:.1f} days for {len(snapshot.colonists)} colonists. Keep {SAFE_FOOD_DAYS} days or more.",
            " ".join(steps),
        )
    ]


def find_cold_room_problems(snapshot: GameSnapshot) -> list[Problem]:
    return [
        make_problem(
            "cold_room",
            f"The {room.role} (room {room.id}, cell {room.x}, {room.z}) is {room.temperature:.0f}C.",
            "Heat it. Build or fuel a heater or a campfire inside the room.",
        )
        for room in snapshot.rooms
        if room.temperature < 0
    ]


def stock_count(snapshot: GameSnapshot, def_name: str) -> int:
    return sum(item.count for item in snapshot.stock if item.def_name == def_name)


def find_fuel_problems(snapshot: GameSnapshot) -> list[Problem]:
    helpers = colonists_who_can_act(snapshot)
    problems: list[Problem] = []
    for producer in snapshot.power_producers:
        fuel = FUEL_BY_GENERATOR.get(producer.def_name)
        if fuel is None or producer.producing_count >= producer.count:
            continue
        have = stock_count(snapshot, fuel)
        if have == 0 and fuel == WOOD:
            fix = f"You have 0 {fuel}. The no_wood problem says where to get it."
        elif have == 0:
            fix = f"You have 0 {fuel}. Get {fuel} first."
        elif helpers:
            list_orders = rw_call(
                "order_pawn", {"id": helpers[0].id, "x": producer.x, "z": producer.z}
            )
            fix = f"Refuel it. List the orders {helpers[0].name} can give there with {list_orders}, then run the refuel option."
        else:
            fix = "Nobody can refuel it now."
        problems.append(
            make_problem(
                "no_fuel",
                f"The {producer.label} at ({producer.x}, {producer.z}) is not running ({producer.producing_count} of {producer.count} producing). {fuel} in stock: {have}.",
                fix,
            )
        )
    return problems


def wood_needed_for_construction(snapshot: GameSnapshot) -> int:
    return sum(
        max(need.needed - need.delivered, 0)
        for site in snapshot.construction_sites
        for need in site.materials
        if need.def_name == WOOD
    )


def describe_fuel(building: FuelBuilding) -> str:
    if building.fuel is None or building.capacity is None:
        return f"{building.label} at ({building.x}, {building.z})"
    time_left = f", {building.time_left}" if building.time_left else ""
    return f"{building.label} at ({building.x}, {building.z}) {building.fuel:g}/{building.capacity:g}{time_left}"


def spare_wooden_buildings(snapshot: GameSnapshot) -> list[Building]:
    labels = [building.label for building in snapshot.wooden_buildings]
    return [building for building in snapshot.wooden_buildings if labels.count(building.label) > 1]


def find_wood_problems(snapshot: GameSnapshot) -> list[Problem]:
    if stock_count(snapshot, WOOD) > 0:
        return []
    needed = wood_needed_for_construction(snapshot)
    if not snapshot.fuel_buildings and needed == 0:
        return []

    uses: list[str] = []
    if snapshot.fuel_buildings:
        uses.append("these burn wood: " + "; ".join(describe_fuel(building) for building in snapshot.fuel_buildings))
    if needed:
        uses.append(f"blueprints and frames need {needed} more")
    steps: list[str] = []
    tree_count = sum(tree.count for tree in snapshot.trees)
    if tree_count:
        steps.append(
            f"Cut trees: {tree_count} left ({', '.join(f'{tree.label} x{tree.count}' for tree in snapshot.trees)}). Never cut the anima tree."
        )
    spares = spare_wooden_buildings(snapshot)
    if spares:
        steps.append(
            f"Deconstruct a spare wooden building for wood, such as the {spares[0].label} at ({spares[0].x}, {spares[0].z}): {rw_call('designate', {'designator': 'Designator_Deconstruct', 'id': spares[0].id})}."
        )
    steps.append("Buy wood from a trader.")
    return [
        make_problem(
            "no_wood",
            f"No wood on the map, and {' and '.join(uses)}.",
            " ".join(steps),
        )
    ]


def forbidden_item_group(
    item: ForbiddenItem, nutrition_by_def: dict[str, float]
) -> int:
    if item.def_name == "Silver":
        return 0
    if nutrition_by_def.get(item.def_name, 0.0) > 0:
        return 1
    if item.def_name.startswith(("Gun_", "MeleeWeapon_")):
        return 2
    if item.def_name.startswith("Medicine"):
        return 3
    if item.def_name == "Steel":
        return 4
    return 5


def find_forbidden_problems(snapshot: GameSnapshot) -> list[Problem]:
    items = sorted(
        snapshot.forbidden_items,
        key=lambda item: forbidden_item_group(item, snapshot.nutrition_by_def),
    )
    return [
        make_problem(
            "forbidden_useful",
            f"{item.label} at ({item.x}, {item.z}) is forbidden, so nobody can use it.",
            rw_call("do_thing_action", {"id": item.id, "label": "Allow"}),
        )
        for item in items
    ]


def material_shortfalls(snapshot: GameSnapshot) -> list[MaterialShortfall]:
    still_needed: dict[str, int] = {}
    sites_by_material: dict[str, dict[str, int]] = {}
    for site in snapshot.construction_sites:
        for need in site.materials:
            missing = need.needed - need.delivered
            if missing <= 0:
                continue
            material = need.def_name or need.label
            still_needed[material] = still_needed.get(material, 0) + missing
            site_counts = sites_by_material.setdefault(material, {})
            site_counts[site.builds] = site_counts.get(site.builds, 0) + 1

    shortfalls = [
        MaterialShortfall(material=material, needed=needed, have=stock_count(snapshot, material), sites=sites_by_material[material])
        for material, needed in still_needed.items()
    ]
    return [shortfall for shortfall in shortfalls if shortfall.have < shortfall.needed]


def describe_sites(site_counts: dict[str, int]) -> str:
    return ", ".join(builds if count == 1 else f"{builds} x{count}" for builds, count in site_counts.items())


def find_material_problems(snapshot: GameSnapshot) -> list[Problem]:
    return [
        make_problem(
            "missing_materials",
            f"{describe_sites(shortfall.sites)} needs {shortfall.material} {shortfall.needed}, have {shortfall.have}.",
            f"Get {shortfall.needed - shortfall.have} more {shortfall.material} by cutting, mining, crafting or buying it, or cancel blueprints you cannot supply.",
        )
        for shortfall in material_shortfalls(snapshot)
    ]


def find_alert_problems(snapshot: GameSnapshot, kinds_found: set[str]) -> list[Problem]:
    problems: list[Problem] = []
    for alert in snapshot.alerts:
        if alert.priority not in ("High", "Critical"):
            continue
        kind = ALERT_KINDS.get(alert.label, "alert")
        if kind in kinds_found:
            continue
        first_line = alert.explanation.splitlines()[0] if alert.explanation else ""
        problems.append(
            make_problem(
                kind,
                f"Alert {alert.label} ({alert.priority}): {first_line}",
                f"Read the full alert with {rw_call('get_alerts', {})}.",
            )
        )
    return problems


def find_problems(snapshot: GameSnapshot) -> list[Problem]:
    problems = (
        find_hostile_problems(snapshot)
        + find_hold_problems(snapshot)
        + find_colonist_problems(snapshot)
        + find_food_problems(snapshot)
        + find_cold_room_problems(snapshot)
        + find_fuel_problems(snapshot)
        + find_wood_problems(snapshot)
        + find_unburied_problems(snapshot)
        + find_forbidden_problems(snapshot)
        + find_material_problems(snapshot)
    )
    problems += find_mood_problems(snapshot, {problem.kind for problem in problems})
    problems += find_alert_problems(snapshot, {problem.kind for problem in problems})
    return sorted(problems, key=lambda problem: PROBLEM_ORDER.index(problem.kind))
