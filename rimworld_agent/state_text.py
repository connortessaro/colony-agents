from rimworld_agent.game_facts import WOOD
from rimworld_agent.snapshot import (
    FuelBuilding,
    GameSnapshot,
    Problem,
    Thought,
    WildAnimal,
)

SHOWN_THOUGHT_COUNT = 5


def describe_thoughts(thoughts: list[Thought]) -> str:
    return ", ".join(f"{thought.mood_offset} {thought.label}" for thought in thoughts)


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


def describe_fuel(building: FuelBuilding) -> str:
    if building.fuel is None or building.capacity is None:
        return f"{building.label} at ({building.x}, {building.z})"
    time_left = f", {building.time_left}" if building.time_left else ""
    return f"{building.label} at ({building.x}, {building.z}) {building.fuel:g}/{building.capacity:g}{time_left}"


def format_traits(snapshot: GameSnapshot) -> list[str]:
    lines = ["Traits"]
    for colonist in snapshot.colonists:
        traits = [
            trait.label if trait.note is None else f"{trait.label} ({trait.note})"
            for trait in colonist.traits
        ]
        lines.append(f"  {colonist.name}: {', '.join(traits) or 'none'}")
    return lines


def format_mood_thoughts(snapshot: GameSnapshot) -> list[str]:
    lines = ["Mood thoughts, worst first"]
    for colonist in snapshot.colonists:
        worst = colonist.negative_thoughts[:SHOWN_THOUGHT_COUNT]
        lines.append(f"  {colonist.name} (mood {colonist.mood}): {describe_thoughts(worst) or 'no bad thoughts'}")
    return lines


def format_wood(snapshot: GameSnapshot) -> list[str]:
    tree_count = snapshot.trees_left()
    trees = ", ".join(f"{tree.label} x{tree.count}" for tree in snapshot.trees)
    lines = [
        "Wood",
        f"  {snapshot.stock_count(WOOD)} in stock | construction still needs {snapshot.wood_needed_for_construction()} | {tree_count} trees to cut{f' ({trees})' if trees else ''}, not counting the anima tree, which you must never cut",
    ]
    for building in snapshot.fuel_buildings:
        lines.append(f"  fuel: {describe_fuel(building)}")
    wooden_counts: dict[str, int] = {}
    for building in snapshot.wooden_buildings:
        wooden_counts[building.label] = wooden_counts.get(building.label, 0) + 1
    if wooden_counts:
        lines.append(
            "  could deconstruct for wood: "
            + ", ".join(label if count == 1 else f"{label} x{count}" for label, count in wooden_counts.items())
        )
    return lines


def format_food_sources(snapshot: GameSnapshot) -> list[str]:
    if not snapshot.food_is_low():
        return []
    edible = [item for item in snapshot.stock if snapshot.is_food(item.def_name)]
    lines = ["Food sources"]
    lines.append(
        "  stock: " + (", ".join(f"{item.label} {item.count}" for item in edible) or "nothing edible")
    )
    animals_by_kind: dict[str, list[WildAnimal]] = {}
    for animal in snapshot.animals_nearest_first():
        animals_by_kind.setdefault(animal.kind, []).append(animal)
    for kind, animals in animals_by_kind.items():
        nearest = animals[0]
        details = [
            f"nearest {nearest.id} {snapshot.distance_from_base(nearest.x, nearest.z)} cells from the base",
            f"{sum(animal.marked_for_hunt for animal in animals)} marked for hunting",
        ]
        if nearest.revenge_percent:
            details.append(f"{nearest.revenge_percent}% chance it fights back")
        manhunters = sum(animal.manhunter for animal in animals)
        if manhunters:
            details.append(f"{manhunters} MANHUNTER, do not hunt")
        lines.append(f"  animals: {kind} x{len(animals)} | {' | '.join(details)}")
    if not animals_by_kind:
        lines.append("  animals: none on the map")
    for line in describe_food_plants(snapshot):
        lines.append(f"  plants: {line}")
    return lines


def format_state(snapshot: GameSnapshot, problems: list[Problem]) -> str:
    clock = "PAUSED" if snapshot.paused else "RUNNING"
    lines = [
        f"{clock} | {snapshot.date}, {snapshot.hour}h | outdoors {snapshot.outdoor_temperature:.0f}C"
    ]
    if snapshot.dialog_open:
        lines.append(
            "A dialog is open in the game. Check it with: uv run rw call list_windows '{}'"
        )

    lines.append("")
    lines.append("Colonists")
    for colonist in snapshot.colonists:
        food = "?" if colonist.food_percent is None else f"{colonist.food_percent}%"
        parts = [
            f"  {colonist.name} ({colonist.id})",
            f"mood {colonist.mood}",
            f"food {food}",
            f"weapon {colonist.weapon or 'none'}",
            f"job {colonist.job or 'none'}",
        ]
        if colonist.mental_state:
            parts.append(f"MENTAL BREAK {colonist.mental_state}")
        if colonist.downed:
            parts.append("DOWNED")
        lines.append(" | ".join(parts))

    lines.append("")
    lines.append("Rooms")
    for room in snapshot.rooms:
        lines.append(
            f"  {room.role} (room {room.id}, {room.cell_count} cells, cell {room.x},{room.z}) | {room.temperature:.0f}C"
        )
    if not snapshot.rooms:
        lines.append("  no rooms")

    for section in (
        format_traits(snapshot),
        format_mood_thoughts(snapshot),
        format_wood(snapshot),
        format_food_sources(snapshot),
    ):
        if section:
            lines.append("")
            lines.extend(section)

    lines.append("")
    lines.append("Problems, highest rank first. Fix them top to bottom.")
    for number, problem in enumerate(problems, start=1):
        lines.append(
            f"{number}. [rank {problem.rank} {problem.kind}] {problem.summary}"
        )
        lines.append(f"   fix: {problem.fix}")
    if not problems:
        lines.append("  none")
    return "\n".join(lines)
