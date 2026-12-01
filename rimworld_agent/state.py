import math
import re
from dataclasses import dataclass

from rimworld_agent.command_lines import rw_call, rw_order
from rimworld_agent.hold import hold_area_label
from rimworld_agent.snapshot import (
    ADDICTION_DRUGS,
    WOOD,
    Building,
    Colonist,
    DrugItem,
    ForbiddenItem,
    FuelBuilding,
    GameSnapshot,
    Grave,
    Problem,
    Thought,
)

NUTRITION_PER_COLONIST_PER_DAY = 1.6
SAFE_FOOD_DAYS = 5
BREAK_RISK_MOOD = 20
FEEDING_NEEDED_FOOD_PERCENT = 40
MOOD_PROBLEM_COUNT = 3
SHOWN_THOUGHT_COUNT = 5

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


@dataclass(frozen=True)
class MaterialShortfall:
    material: str
    needed: int
    have: int
    sites: dict[str, int]


def make_problem(kind: str, summary: str, fix: str) -> Problem:
    return Problem(rank=PROBLEM_RANKS[kind], kind=kind, summary=summary, fix=fix)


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
