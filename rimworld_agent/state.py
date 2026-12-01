import json
import re
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Protocol

from rimworld_agent.client import CACHE_DIR, DEFAULT_TIMEOUT_SECONDS, GameServerError

NUTRITION_CACHE = CACHE_DIR / "nutrition.json"
NUTRITION_PER_COLONIST_PER_DAY = 1.6
SAFE_FOOD_DAYS = 5
BREAK_RISK_MOOD = 20
LONGEST_WAIT_SECONDS = 90
OLDEST_WAIT_CAP_SECONDS = 600

PROBLEM_RANKS: dict[str, int] = {
    "hostiles": 1,
    "downed": 1,
    "mental_break": 1,
    "food_runway": 2,
    "cold_room": 3,
    "no_fuel": 3,
    "break_risk": 4,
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


class ToolCaller(Protocol):
    def call_tool(
        self,
        name: str,
        args: dict[str, Any],
        timeout_seconds: float = DEFAULT_TIMEOUT_SECONDS,
    ) -> Any: ...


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


def wait_game_hours(client: ToolCaller, hours: float) -> Any:
    try:
        result = client.call_tool(
            "wait_for_event",
            {"maxGameHours": hours, "maxSeconds": LONGEST_WAIT_SECONDS, "pause": "always"},
            timeout_seconds=LONGEST_WAIT_SECONDS + 15,
        )
    except GameServerError as error:
        if is_stale_wait_error(str(error)):
            raise WaitAlreadyRunning() from error
        raise
    if isinstance(result, dict) and result.get("ok") is False:
        error_text = str(result.get("error") or "")
        if is_stale_wait_error(error_text):
            raise WaitAlreadyRunning()
        raise GameServerError(f"`wait_for_event` failed: {error_text}")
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


def read_colonist(client: ToolCaller, listed: dict[str, Any]) -> Colonist:
    pawn = client.call_tool("get_pawn", {"id": listed["id"]})
    needs = client.call_tool("get_pawn", {"id": listed["id"], "tab": "needs"})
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
        downed=bool(pawn.get("downed") or listed.get("downed")),
        x=pawn.get("x"),
        z=pawn.get("z"),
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


def read_game(
    client: ToolCaller, nutrition_cache: Path = NUTRITION_CACHE
) -> GameSnapshot:
    status = pause_if_running(client)
    conditions = client.call_tool("get_conditions", {})
    listed_colonists = client.call_tool("list_colonists", {}).get("colonists") or []
    colonists = tuple(read_colonist(client, listed) for listed in listed_colonists)
    rooms = read_rooms(client.call_tool("room_graph", {}))

    readout = client.call_tool("get_resource_readout", {})
    stock = tuple(
        StockItem(def_name=item["defName"], label=item["label"], count=item["count"])
        for category in readout.get("categories") or []
        for item in category.get("items") or []
    )
    construction_sites = read_construction_sites(client, stock)

    unmanaged = client.call_tool(
        "list_unmanaged_items", {"limit": 2000, "confirm": True}
    )
    forbidden_items = tuple(
        ForbiddenItem(
            id=item["id"],
            label=item["label"],
            def_name=item["def"],
            x=item["x"],
            z=item["z"],
        )
        for item in unmanaged.get("items") or []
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


def find_colonist_problems(snapshot: GameSnapshot) -> list[Problem]:
    helpers = colonists_who_can_act(snapshot)
    problems: list[Problem] = []
    for colonist in snapshot.colonists:
        if colonist.downed:
            other_helpers = [helper for helper in helpers if helper.id != colonist.id]
            if other_helpers:
                list_orders = rw_call(
                    "order_pawn", {"id": other_helpers[0].id, "targetId": colonist.id}
                )
                fix = f"Carry them to a bed. List the orders {other_helpers[0].name} can give with {list_orders}, then run the rescue option."
            else:
                fix = "Nobody can carry them. Make a bed reachable and keep the area warm."
            problems.append(
                make_problem(
                    "downed",
                    f"{colonist.name} ({colonist.id}) is downed at ({colonist.x}, {colonist.z}).",
                    fix,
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
            needs_call = rw_call("get_pawn", {"id": colonist.id, "tab": "needs"})
            problems.append(
                make_problem(
                    "break_risk",
                    f"{colonist.name} ({colonist.id}) has mood {colonist.mood}, close to a mental break.",
                    f"See the thoughts that lower the mood with {needs_call}. Fix the largest one you can, such as food, warmth, a bed or a table.",
                )
            )
    return problems


def food_days(snapshot: GameSnapshot) -> float:
    total_nutrition = sum(
        item.count * snapshot.nutrition_by_def.get(item.def_name, 0.0)
        for item in snapshot.stock
    )
    return total_nutrition / (len(snapshot.colonists) * NUTRITION_PER_COLONIST_PER_DAY)


def find_food_problems(snapshot: GameSnapshot) -> list[Problem]:
    if not snapshot.colonists:
        return []
    days = food_days(snapshot)
    if days >= SAFE_FOOD_DAYS:
        return []
    wildlife_call = rw_call("list_wildlife", {})
    return [
        make_problem(
            "food_runway",
            f"Food lasts {days:.1f} days for {len(snapshot.colonists)} colonists. Keep {SAFE_FOOD_DAYS} days or more.",
            f"Get food now. Allow any forbidden food below, hunt animals from {wildlife_call}, or buy food from a trader.",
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
        if have == 0:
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
        + find_colonist_problems(snapshot)
        + find_food_problems(snapshot)
        + find_cold_room_problems(snapshot)
        + find_fuel_problems(snapshot)
        + find_forbidden_problems(snapshot)
        + find_material_problems(snapshot)
    )
    problems += find_alert_problems(snapshot, {problem.kind for problem in problems})
    return sorted(problems, key=lambda problem: PROBLEM_ORDER.index(problem.kind))
