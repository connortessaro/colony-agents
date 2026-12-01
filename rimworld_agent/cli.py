import argparse
import json
import sys
from datetime import datetime
from typing import Any

from rimworld_agent import hold
from rimworld_agent.area_map import area_map_json, format_area_map, read_area_map
from rimworld_agent.client import (
    GameClient,
    GameRefused,
    GameServerError,
    RefusedCall,
    load_tool_list,
)
from rimworld_agent.orders import OrderNotChosen, order_by_text
from rimworld_agent.pawn_facts import fight_json, format_fight, read_pawn_facts
from rimworld_agent.pawn_log import (
    DEFAULT_LINE_COUNT,
    format_pawn_log,
    pawn_log_json,
    read_pawn_log,
)
from rimworld_agent.saves import save_and_check
from rimworld_agent.why import format_why, read_why, why_json
from rimworld_agent.waits import (
    CONDITION_EXAMPLES,
    StopCondition,
    format_dialog,
    outcome_json,
    parse_stop_condition,
    read_pausing_dialog,
    stopped_by_dialog,
    wait_game_hours,
    wait_until,
)
from rimworld_agent.read_game import read_game
from rimworld_agent.snapshot import (
    WOOD,
    GameSnapshot,
    Problem,
    WildAnimal,
)
from rimworld_agent.state import (
    SAFE_FOOD_DAYS,
    SHOWN_THOUGHT_COUNT,
    describe_food_plants,
    describe_fuel,
    describe_thoughts,
    distance_from_base,
    find_problems,
    food_days,
    stock_count,
    wood_needed_for_construction,
)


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
    tree_count = sum(tree.count for tree in snapshot.trees)
    trees = ", ".join(f"{tree.label} x{tree.count}" for tree in snapshot.trees)
    lines = [
        "Wood",
        f"  {stock_count(snapshot, WOOD)} in stock | construction still needs {wood_needed_for_construction(snapshot)} | {tree_count} trees to cut{f' ({trees})' if trees else ''}, not counting the anima tree, which you must never cut",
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
    if not snapshot.colonists or food_days(snapshot) >= SAFE_FOOD_DAYS:
        return []
    edible = [
        item
        for item in snapshot.stock
        if snapshot.nutrition_by_def.get(item.def_name, 0.0) > 0
    ]
    lines = ["Food sources"]
    lines.append(
        "  stock: " + (", ".join(f"{item.label} {item.count}" for item in edible) or "nothing edible")
    )
    animals_by_kind: dict[str, list[WildAnimal]] = {}
    for animal in sorted(
        snapshot.wild_animals,
        key=lambda animal: distance_from_base(snapshot, animal.x, animal.z) or 0,
    ):
        animals_by_kind.setdefault(animal.kind, []).append(animal)
    for kind, animals in animals_by_kind.items():
        nearest = animals[0]
        details = [
            f"nearest {nearest.id} {distance_from_base(snapshot, nearest.x, nearest.z)} cells from the base",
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


def format_tool_arguments(tool: dict[str, Any]) -> str:
    schema = tool.get("inputSchema") or {}
    required = set(schema.get("required") or [])
    lines = [tool["name"], f"  {tool.get('description', '')}", "", "Arguments"]
    for name, spec in (schema.get("properties") or {}).items():
        details = [
            spec.get("type", "any"),
            "required" if name in required else "optional",
        ]
        if "enum" in spec:
            details.append("one of " + ", ".join(map(str, spec["enum"])))
        lines.append(f"  {name} ({', '.join(details)}): {spec.get('description', '')}")
    if not schema.get("properties"):
        lines.append("  none")
    return "\n".join(lines)


def print_state(client: GameClient) -> None:
    snapshot = read_game(client)
    print(format_state(snapshot, find_problems(snapshot)))


def run_state(_: argparse.Namespace) -> None:
    print_state(GameClient(load_tool_list()))


def run_call(arguments: argparse.Namespace) -> None:
    try:
        tool_args = json.loads(arguments.args)
    except json.JSONDecodeError as error:
        raise SystemExit(f"The arguments are not valid JSON: {error}") from error
    if not isinstance(tool_args, dict):
        raise SystemExit(
            'The arguments must be a JSON object, such as \'{"id": "Human300"}\'.'
        )
    result = GameClient(load_tool_list()).call_tool(arguments.tool, tool_args)
    print(result if isinstance(result, str) else json.dumps(result, indent=1))


def run_tools(arguments: argparse.Namespace) -> None:
    tool_list = load_tool_list(refresh=arguments.refresh)
    if arguments.tool is None:
        for tool in tool_list:
            first_line = (
                (tool.get("description") or "").splitlines()[0]
                if tool.get("description")
                else ""
            )
            print(f"{tool['name']}: {first_line[:120]}")
        return
    matching = [tool for tool in tool_list if tool["name"] == arguments.tool]
    if not matching:
        raise SystemExit(
            f"There is no tool named `{arguments.tool}`. Run `uv run rw tools` to list them."
        )
    print(format_tool_arguments(matching[0]))


def run_order(arguments: argparse.Namespace) -> None:
    client = GameClient(load_tool_list())
    result = order_by_text(
        client, arguments.pawn, arguments.target, arguments.text, arguments.queue
    )
    print(json.dumps(result, indent=1))


def run_map(arguments: argparse.Namespace) -> None:
    client = GameClient(load_tool_list())
    area_map = read_area_map(client, arguments.x, arguments.z, arguments.radius)
    if arguments.json:
        print(json.dumps(area_map_json(area_map), indent=1))
    else:
        print(format_area_map(area_map))


def run_fight(arguments: argparse.Namespace) -> None:
    client = GameClient(load_tool_list())
    first = read_pawn_facts(client, arguments.pawn)
    second = read_pawn_facts(client, arguments.other)
    if arguments.json:
        print(json.dumps(fight_json(first, second), indent=1))
    else:
        print(format_fight(first, second))


def run_log(arguments: argparse.Namespace) -> None:
    client = GameClient(load_tool_list())
    log = read_pawn_log(client, arguments.pawn, arguments.last)
    if arguments.json:
        print(json.dumps(pawn_log_json(log), indent=1))
    else:
        print(format_pawn_log(log))


def run_why(arguments: argparse.Namespace) -> None:
    client = GameClient(load_tool_list())
    why = read_why(client, arguments.pawn)
    if arguments.json:
        print(json.dumps(why_json(why), indent=1))
    else:
        print(format_why(why))


def run_hold(arguments: argparse.Namespace) -> None:
    if arguments.off == bool(arguments.corners) or (
        arguments.corners and len(arguments.corners) != 4
    ):
        print(
            "Give four corner numbers, minX minZ maxX maxZ, or --off alone. Nothing was sent to the game.",
            file=sys.stderr,
        )
        sys.exit(2)
    client = GameClient(load_tool_list())
    if arguments.off:
        result = hold.release_pawn(client, arguments.pawn, hold.HOLDS_FILE)
    else:
        result = hold.hold_pawn(
            client, arguments.pawn, hold.Rectangle(*arguments.corners), hold.HOLDS_FILE
        )
    print(json.dumps(result, indent=1))


def run_save(arguments: argparse.Namespace) -> None:
    client = GameClient(load_tool_list())
    result = save_and_check(client, arguments.name, datetime.now())
    print(json.dumps(result))


def stop_condition_argument(text: str) -> StopCondition:
    try:
        return parse_stop_condition(text)
    except ValueError as error:
        raise argparse.ArgumentTypeError(str(error)) from error


def run_wait(arguments: argparse.Namespace) -> None:
    client = GameClient(load_tool_list())
    if arguments.until is None:
        last_reply = wait_game_hours(client, arguments.hours)
        print(f"Wait ended: {json.dumps(last_reply)}")
    else:
        outcome = wait_until(client, arguments.hours, arguments.until)
        last_reply = outcome.last_reply
        print(f"Wait ended: {json.dumps(outcome_json(outcome))}")
    if stopped_by_dialog(last_reply):
        print(format_dialog(read_pausing_dialog(client)))
    print()
    print_state(client)


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="rw", description="Read RimWorld state and make checked game tool calls."
    )
    commands = parser.add_subparsers(dest="command", required=True)

    state = commands.add_parser(
        "state",
        help="Pause the game and print colonists, rooms and ranked problems with fixes.",
    )
    state.set_defaults(run=run_state)

    call = commands.add_parser(
        "call", help="Check the arguments against the tool schema, then call the tool."
    )
    call.add_argument("tool")
    call.add_argument("args", nargs="?", default="{}", help="JSON object of arguments")
    call.set_defaults(run=run_call)

    tools = commands.add_parser(
        "tools", help="List the game tools, or show one tool's arguments."
    )
    tools.add_argument("tool", nargs="?")
    tools.add_argument(
        "--refresh",
        action="store_true",
        help="Fetch the tool list from the game server again.",
    )
    tools.set_defaults(run=run_tools)

    order = commands.add_parser(
        "order",
        help="Give a pawn the right-click order whose label contains TEXT.",
    )
    order.add_argument("pawn", help="Pawn id, such as Human300")
    order.add_argument("target", help="Target thing id, such as Human45697")
    order.add_argument("text", help="Part of the option label, such as feed or rescue")
    order.add_argument(
        "--queue",
        action="store_true",
        help="Do it after the current job instead of now.",
    )
    order.set_defaults(run=run_order)

    wait = commands.add_parser(
        "wait",
        help="Let game time run, pause again when it ends, then print the state.",
    )
    wait.add_argument("hours", type=float, help="In-game hours to wait")
    wait.add_argument(
        "--until",
        type=stop_condition_argument,
        help=f"Wait in short steps and stop as soon as this holds: {CONDITION_EXAMPLES}. hostile-within:N stops when a hostile is N cells or fewer from a colonist. hurt stops when a colonist loses health. bleeding-under:H stops when a colonist would die from bleeding in under H hours.",
    )
    wait.set_defaults(run=run_wait)

    save = commands.add_parser(
        "save",
        help="Save the game under a new NAME, then check that the save file is new.",
    )
    save.add_argument("name", help="Save file name, such as pre-raid-day44")
    save.set_defaults(run=run_save)

    area_map = commands.add_parser(
        "map",
        help="Print a text map around a cell with walls, doors, buildings and pawns, and say which side of each door is inside.",
    )
    area_map.add_argument("x", type=int, help="Center cell x")
    area_map.add_argument("z", type=int, help="Center cell z")
    area_map.add_argument("radius", type=int, nargs="?", default=6, help="Cells from the center to each edge, default 6")
    area_map.add_argument("--json", action="store_true", help="Print the map as JSON.")
    area_map.set_defaults(run=run_map)

    fight = commands.add_parser(
        "fight",
        help="Print two pawns' health, speed, bleeding, weapon and combat stats side by side, with where each number comes from.",
    )
    fight.add_argument("pawn", help="Pawn id, such as Human997")
    fight.add_argument("other", help="The other pawn's id")
    fight.add_argument("--json", action="store_true", help="Print the facts as JSON.")
    fight.set_defaults(run=run_fight)

    log = commands.add_parser(
        "log",
        help="Print the combat lines of a pawn's log, newest first. Read them before you say what happened in a fight.",
    )
    log.add_argument("pawn", help="Pawn id, such as Human997")
    log.add_argument("--last", type=int, default=DEFAULT_LINE_COUNT, help=f"How many lines, default {DEFAULT_LINE_COUNT}")
    log.add_argument("--json", action="store_true", help="Print the lines as JSON.")
    log.set_defaults(run=run_log)

    why = commands.add_parser(
        "why",
        help="Print the facts that decide a pawn's next job: job, drafted, hostility response, hold area, nearest hostile and recent log, with warnings.",
    )
    why.add_argument("pawn", help="Pawn id, such as Human997")
    why.add_argument("--json", action="store_true", help="Print the facts as JSON.")
    why.set_defaults(run=run_why)

    hold_command = commands.add_parser(
        "hold",
        help="Keep an undrafted colonist inside a rectangle: make the area hold-PAWN_ID, assign it, and set the hostility response to Flee. --off undoes all three.",
    )
    hold_command.add_argument("pawn", help="Colonist id, such as Human997")
    hold_command.add_argument("corners", type=int, nargs="*", help="minX minZ maxX maxZ")
    hold_command.add_argument("--off", action="store_true", help="Unassign and delete the hold area and restore the earlier hostility response.")
    hold_command.set_defaults(run=run_hold)
    return parser


def main() -> None:
    arguments = build_parser().parse_args()
    try:
        arguments.run(arguments)
    except RefusedCall as refused:
        print(
            f"Refused the `{refused.tool_name}` call. Nothing was sent to the game.",
            file=sys.stderr,
        )
        for problem in refused.problems:
            print(f"  {problem}", file=sys.stderr)
        print(
            f"See the arguments with: uv run rw tools {refused.tool_name}",
            file=sys.stderr,
        )
        sys.exit(2)
    except OrderNotChosen as not_chosen:
        print(not_chosen, file=sys.stderr)
        sys.exit(2)
    except GameRefused as refused:
        print(refused, file=sys.stderr)
        print(json.dumps(refused.reply, indent=1), file=sys.stderr)
        sys.exit(1)
    except GameServerError as error:
        print(error, file=sys.stderr)
        sys.exit(1)
