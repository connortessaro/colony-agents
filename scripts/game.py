import json
import math
import os
import re
import subprocess
import sys
import time
import urllib.request
from dataclasses import dataclass
from typing import Callable

GABS_URL = "http://localhost:8765/mcp"
GAME_ID = "rimworld"
PROJECT_FOLDER = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOAD_PERMISSION_FILE = os.path.join(PROJECT_FOLDER, ".allow-load")
LONGEST_SUPERFAST_RUN_MS = 10000
LONGEST_RUN_MS = 25000
LOGS_FOLDER = os.path.join(PROJECT_FOLDER, "logs")
SCREENS_FOLDER = os.path.join(LOGS_FOLDER, "screens")
SCREEN_SIZE_FILE = os.path.join(LOGS_FOLDER, "screen-size")
KEPT_SCREENSHOTS = 30
LARGEST_MAP_SIDE = 32
MOST_CELLS_LISTED_PER_THING = 8
BACKGROUND_THING_PREFIXES = ("Plant_Grass", "Mote", "Filth")
PAWN_SYMBOLS = {"colonist": "@", "hostile": "!", "animal": "a"}
PAWN_KINDS_LOWEST_FIRST = ("animal", "colonist", "hostile")
MAP_LEGEND = (
    "legend: @ colonist  ! hostile  a animal  # wall or other blocking thing  + door  "
    "T tree or plant  o other thing  . open ground  ~ blocked ground  ? fogged  (blank = not read)"
)
PLAY_FOR_TOOL = "rimworld_rimworld_play_for"
PLAY_UNTIL_LETTER_TOOL = "rimworld_rimworld_play_until_letter"
TIME_TOOLS = ("rimworld_rimworld_play_for", "rimworld_rimworld_play_until_letter")
LOAD_TOOL = "rimworld_rimworld_load_game_ready"
LIST_COLONISTS_TOOL = "rimworld_rimworld_list_colonists"
PAWN_STATUS_TOOL = "rimworld_colony_pawn_status"
UI_LAYOUT_TOOL = "rimworld_rimworld_get_ui_layout"


class WrongUsage(Exception):
    pass


def post_to_gabs(tool_name, arguments):
    body = json.dumps(
        {
            "jsonrpc": "2.0",
            "id": 1,
            "method": "tools/call",
            "params": {"name": tool_name, "arguments": arguments},
        }
    ).encode()
    request = urllib.request.Request(
        GABS_URL, data=body, headers={"Content-Type": "application/json"}
    )
    with urllib.request.urlopen(request, timeout=180) as response:
        reply = json.load(response)
    return reply["result"]["content"][0]["text"]


def call_game_tool_once(tool, arguments):
    return post_to_gabs(
        "games_call_tool", {"gameId": GAME_ID, "tool": tool, "arguments": arguments}
    )


def attention_item_from_text(attention_text):
    try:
        reply = json.loads(attention_text)
    except json.JSONDecodeError:
        found = re.search(r"attn_[A-Za-z0-9_-]+", attention_text)
        if not found:
            return None
        return {"attentionId": found.group(0), "summary": attention_text}
    if not isinstance(reply, dict):
        return None
    return reply.get("attention")


def clear_blocking_attention_item():
    attention_text = post_to_gabs("games_get_attention", {"gameId": GAME_ID})
    attention = attention_item_from_text(attention_text)
    if not attention:
        return False
    print(
        "ATTENTION ITEM CLEARED BY ./game (the earlier call failed): "
        + str(attention.get("summary")),
        file=sys.stderr,
    )
    post_to_gabs(
        "games_ack_attention",
        {"gameId": GAME_ID, "attentionId": attention["attentionId"]},
    )
    return True


def call_game_tool(tool, arguments):
    text = call_game_tool_once(tool, arguments)
    if "requires acknowledgement" in text and clear_blocking_attention_item():
        text = call_game_tool_once(tool, arguments)
    return text


def call_game_tool_json(tool, arguments):
    text = call_game_tool(tool, arguments)
    try:
        return json.loads(text)
    except json.JSONDecodeError:
        raise SystemExit(
            f"STOPPED: {tool} gave no JSON reply, so the game may not be running: {text[:300] or 'empty reply'}"
        )


def living_colonists(colonists_reply):
    return [
        colonist
        for colonist in colonists_reply.get("colonists", [])
        if not colonist.get("dead") and colonist.get("factionIsPlayer")
    ]


def living_colonist_names(colonists_reply):
    return [colonist["name"] for colonist in living_colonists(colonists_reply)]


def game_is_loaded(colonists_reply):
    return bool(colonists_reply.get("state", {}).get("hasCurrentGame"))


def read_pawn_status(pawn_name):
    return call_game_tool_json(PAWN_STATUS_TOOL, {"pawn": pawn_name})["pawns"][0]


def read_every_pawn_status():
    return {status["name"]: status for status in call_game_tool_json(PAWN_STATUS_TOOL, {}).get("pawns", [])}


def fast_run_refusal(speed, duration_ms):
    if speed == "Ultrafast":
        return "REFUSED: Ultrafast is never allowed. Use Normal."
    if speed == "Superfast" and duration_ms is not None and duration_ms > LONGEST_SUPERFAST_RUN_MS:
        return f"REFUSED: a Superfast run must be {LONGEST_SUPERFAST_RUN_MS} ms or less."
    return None


def load_refusal(permission_file_exists, living_names, loaded):
    if permission_file_exists:
        return None
    if not loaded:
        return (
            "REFUSED: no game is loaded, and restarting the game is not a way to get a reload. "
            "The person running this script restarts the game."
        )
    if not living_names:
        return None
    return (
        "REFUSED: loading a save is only for a new session or when every colonist is dead. "
        + ", ".join(living_names)
        + " is alive. Read the tick and list_colonists instead of reloading."
    )


def load_refusal_now(call_tool):
    if os.environ.get("GAME_FORCE_LOAD") == "1":
        return None
    colonists_reply = call_tool(LIST_COLONISTS_TOOL, {})
    return load_refusal(
        os.path.exists(LOAD_PERMISSION_FILE),
        living_colonist_names(colonists_reply),
        game_is_loaded(colonists_reply),
    )


def use_up_load_permission():
    if os.path.exists(LOAD_PERMISSION_FILE):
        os.remove(LOAD_PERMISSION_FILE)


def long_run_refusal(tool, arguments):
    message = (
        f"REFUSED: a time run must be {LONGEST_RUN_MS} ms or less. A longer run keeps the game "
        "unpaused and blocks every other call, including pause, until it ends."
    )
    if tool == PLAY_FOR_TOOL and arguments.get("durationMs", 0) > LONGEST_RUN_MS:
        return message
    if tool == PLAY_UNTIL_LETTER_TOOL and arguments.get("timeoutMs", 0) > LONGEST_RUN_MS:
        return message
    return None


def with_safe_run_limit(tool, arguments):
    if tool == PLAY_UNTIL_LETTER_TOOL and "timeoutMs" not in arguments:
        return {**arguments, "timeoutMs": LONGEST_RUN_MS}
    return arguments


def refusal_for(tool, arguments):
    if tool in TIME_TOOLS:
        return fast_run_refusal(arguments.get("speed"), arguments.get("durationMs"))
    if tool == LOAD_TOOL:
        return load_refusal_now(call_game_tool_json)
    return None


def list_non_colonist_pawns():
    grid = call_game_tool_json("rimworld_colony_map_grid", {})
    return [pawn for pawn in grid.get("pawns", []) if pawn.get("kind") != "colonist"]


def tiles_between(pawn, colonist):
    return round(math.hypot(pawn["x"] - colonist["position"]["x"], pawn["z"] - colonist["position"]["z"]))


def nearest_colonist(pawn, colonists):
    return min(colonists, key=lambda colonist: tiles_between(pawn, colonist))


def describe_animals_and_hostiles():
    colonists = living_colonists(call_game_tool_json(LIST_COLONISTS_TOOL, {}))
    if not colonists:
        return "no living colonist"
    lines = [f"{colonist['name']} is at ({colonist['position']['x']},{colonist['position']['z']})" for colonist in colonists]
    others = list_non_colonist_pawns()
    others.sort(key=lambda pawn: tiles_between(pawn, nearest_colonist(pawn, colonists)))
    for pawn in others:
        nearest = nearest_colonist(pawn, colonists)
        lines.append(
            f"{pawn['kind']}: {pawn['name']} at ({pawn['x']},{pawn['z']}), "
            f"{tiles_between(pawn, nearest)} tiles from {nearest['name']}, {pawn.get('job')}"
        )
    if not others:
        lines.append("no animals or hostiles on the map")
    return "\n".join(lines)


def describe_colonist(status):
    needs = status["needs"]
    return f"{status['name']} food {needs.get('Food')} mood {needs.get('Mood')} sleep {needs.get('Sleep')} job: {status.get('job')}"


def describe_wounds(status):
    hediffs = status.get("hediffs", [])
    bleeding = [hediff.get("label") for hediff in hediffs if hediff.get("bleeding")]
    return (
        f"{status['name']} wounds: {len(hediffs)} total, bleeding: {', '.join(bleeding) or 'none'} | "
        f"bleed per day {status.get('bleedRatePerDay')} | pain {status.get('pain')} | downed {status.get('downed')}"
    )


def statuses_of_living_colonists(colonists):
    status_by_name = read_every_pawn_status()
    return [status_by_name[colonist["name"]] for colonist in colonists if colonist["name"] in status_by_name]


def state_line(listing, colonists, statuses):
    state = listing.get("state", {})
    parts = [f"tick {state.get('tick')} {'paused' if state.get('paused') else 'RUNNING'}"]
    parts += [describe_colonist(status) for status in statuses] or ["NO LIVING COLONIST"]
    hostile_pawns = [pawn for pawn in list_non_colonist_pawns() if pawn["kind"] == "hostile"]
    if hostile_pawns and colonists:
        parts.append(
            "HOSTILE: "
            + ", ".join(f"{pawn['name']} {tiles_between(pawn, nearest_colonist(pawn, colonists))} tiles" for pawn in hostile_pawns)
        )
    else:
        parts.append("no hostiles")
    letters = call_game_tool_json("rimworld_rimworld_list_letters", {}).get("letters", [])
    if letters:
        parts.append("letters: " + "; ".join(letter["label"] for letter in letters))
    alerts = call_game_tool_json("rimworld_rimworld_list_alerts", {}).get("alerts", [])
    active = [alert["label"] for alert in alerts if alert.get("active")]
    if active:
        parts.append("alerts: " + ", ".join(active))
    return "STATE " + " | ".join(parts)


def describe_state():
    listing = call_game_tool_json(LIST_COLONISTS_TOOL, {})
    colonists = living_colonists(listing)
    return state_line(listing, colonists, statuses_of_living_colonists(colonists))


def tool_names_from_text(text, query):
    names = [line.strip() for line in text.split("\n")[1:] if line.strip() and " " not in line.strip()]
    if query:
        names = [name for name in names if query.lower() in name.lower()]
    return names


def list_tools(words):
    text = post_to_gabs("games_tool_names", {"gameId": GAME_ID, "limit": 200})
    return "\n".join(tool_names_from_text(text, words[0] if words else None))


def pick_gizmo_by_label(gizmos, label):
    for gizmo in gizmos:
        if gizmo.get("label") and label.lower() in gizmo["label"].lower():
            return gizmo
    return None


def melee_label_refusal(label):
    if label and "melee" in label.lower():
        return "REFUSED: never order a melee attack. Fire from range or walk away."
    return None


def reset_ui():
    lines = []
    ui_state = call_game_tool_json("rimworld_rimworld_get_ui_state", {})
    if ui_state.get("floatMenuOpen"):
        call_game_tool_json("rimworld_rimworld_close_context_menu", {})
        lines.append("closed an open context menu")
    designator_state = call_game_tool_json("rimworld_rimworld_get_designator_state", {})
    if designator_state.get("designatorState", {}).get("hasSelection"):
        call_game_tool_json("rimworld_rimworld_press_key", {"key": "Escape"})
        lines.append("pressed Escape to drop an armed designator")
        designator_state = call_game_tool_json("rimworld_rimworld_get_designator_state", {})
        if designator_state.get("designatorState", {}).get("hasSelection"):
            lines.append("STILL ARMED: a designator is still selected, press Escape once more")
    if ui_state.get("mainTabOpen") and ui_state.get("openMainTabLabel") != "Inspect":
        call_game_tool_json("rimworld_rimworld_close_main_tab", {})
        lines.append("closed the " + str(ui_state.get("openMainTabLabel")) + " tab")
    paused_reply = call_game_tool_json("rimworld_rimworld_pause_game", {})
    tick = paused_reply.get("state", {}).get("tick")
    lines.append(f"game paused at tick {tick}")
    if len(lines) == 1:
        lines.insert(0, "UI was already clear: no menu, no armed designator, no main tab")
    return "\n".join(lines)


def click_cell_menu(pawn_name, x, z, label, draft):
    refusal = melee_label_refusal(label)
    if refusal:
        return refusal
    call_game_tool_json("rimworld_rimworld_pause_game", {})
    call_game_tool_json("rimworld_rimworld_select_pawn", {"pawnName": pawn_name})
    if draft:
        call_game_tool_json("rimworld_rimworld_set_draft", {"pawnName": pawn_name, "drafted": True})
        call_game_tool_json("rimworld_rimworld_select_pawn", {"pawnName": pawn_name})
    call_game_tool_json("rimworld_rimworld_jump_camera_to_cell", {"x": x, "z": z})
    call_game_tool_json("rimworld_rimworld_jump_camera_to_cell", {"x": x, "z": z})
    call_game_tool_json("rimworld_rimworld_right_click_cell", {"x": x, "z": z})
    menu = call_game_tool_json("rimworld_rimworld_get_context_menu_options", {})
    options = menu.get("options") or []
    if not options:
        job = read_pawn_status(pawn_name).get("job")
        return (
            f"NO MENU at ({x},{z}) for {pawn_name}. His job now: {job}. "
            "A right-click with no menu can start a melee order: check the job. "
            "Run ./game ui-reset, check the cell with get_cell_info, and try the cell the target stands on."
        )
    labels = [option.get("label") for option in options]
    lines = [f"MENU at ({x},{z}): " + "; ".join(f"{i + 1}={name}" for i, name in enumerate(labels))]
    if not label:
        call_game_tool_json("rimworld_rimworld_close_context_menu", {})
        lines.append("menu closed. Run again with a label (part of an option name) to choose one.")
        return "\n".join(lines)
    matching = [name for name in labels if name and label.lower() in name.lower()]
    if not matching:
        call_game_tool_json("rimworld_rimworld_close_context_menu", {})
        lines.append(f"NO OPTION contains '{label}'. Menu closed.")
        return "\n".join(lines)
    result = call_game_tool_json(
        "rimworld_rimworld_execute_context_menu_option", {"label": label, "optionIndex": -1}
    )
    call_game_tool_json("rimworld_rimworld_close_context_menu", {})
    job_after = read_pawn_status(pawn_name).get("job")
    lines.append(
        f"chose '{matching[0]}': success {result.get('success')}"
        + (f", message: {result.get('message')}" if not result.get("success") else "")
        + f". {pawn_name} job now: {job_after}"
    )
    return "\n".join(lines)


def press_gizmo(pawn_name, label):
    call_game_tool_json("rimworld_rimworld_select_pawn", {"pawnName": pawn_name})
    gizmos = call_game_tool_json("rimworld_rimworld_list_selected_gizmos", {}).get("gizmos", [])
    chosen = pick_gizmo_by_label(gizmos, label)
    if not chosen:
        names = [gizmo["label"] for gizmo in gizmos if gizmo.get("label")]
        return f"NO GIZMO named '{label}'. Available: " + ", ".join(names) + ". Fire at will only shows while drafted with a ranged weapon."
    call_game_tool_json("rimworld_rimworld_execute_gizmo", {"gizmoId": chosen["id"]})
    call_game_tool_json("rimworld_rimworld_close_context_menu", {})
    return (
        f"pressed '{chosen['label']}'. The game does not report whether a toggle is now on or off, "
        "so you cannot read it back here: take a screenshot and look for a red X on the button."
    )


def describe_status():
    listing = call_game_tool_json(LIST_COLONISTS_TOOL, {})
    colonists = living_colonists(listing)
    statuses = statuses_of_living_colonists(colonists)
    return "\n".join([state_line(listing, colonists, statuses), *(describe_wounds(status) for status in statuses)])


def parse_arguments(raw_text):
    try:
        arguments = json.loads(raw_text)
    except json.JSONDecodeError as error:
        print(f"BAD JSON in the arguments: {error}. Text was: {raw_text}", file=sys.stderr)
        sys.exit(2)
    if not isinstance(arguments, dict):
        print("BAD JSON: the arguments must be an object like {\"key\":\"value\"}.", file=sys.stderr)
        sys.exit(2)
    return arguments


def cell_image_note(x, z, width, height, pixels_per_cell):
    return (
        f"The picture shows cells x {x} to {x + width - 1}, z {z} to {z + height - 1}. "
        f"Each cell is {pixels_per_cell} pixels square. Cell (cx,cz) has its top-left corner at "
        f"column (cx-{x})*{pixels_per_cell}, row ({z + height - 1}-cz)*{pixels_per_cell}. "
        f"Example: the bottom-left cell ({x},{z}) is at column 0, row {(height - 1) * pixels_per_cell}."
    )


def strip_markup(label):
    return re.sub(r"<[^>]+>", "", label)


def is_background_thing(thing):
    return thing["defName"].startswith(BACKGROUND_THING_PREFIXES)


def symbol_for_thing(thing, cell):
    definition = thing["defName"]
    if "Door" in definition:
        return "+"
    if definition.startswith("Plant_"):
        return "T"
    if not cell.get("walkable"):
        return "#"
    return "o"


def cell_symbol(cell, pawn_kind):
    if pawn_kind:
        return PAWN_SYMBOLS[pawn_kind]
    if cell.get("fogged"):
        return "?"
    things = [thing for thing in cell.get("things", []) if not is_background_thing(thing)]
    if things:
        return symbol_for_thing(things[0], cell)
    if not cell.get("walkable"):
        return "~"
    return "."


def ruler_lines(first_x, width):
    columns = range(first_x, first_x + width)
    return "".join(str(x // 10 % 10) for x in columns), "".join(str(x % 10) for x in columns)


def map_rect_refusal(width, height):
    if 1 <= width <= LARGEST_MAP_SIDE and 1 <= height <= LARGEST_MAP_SIDE:
        return None
    return f"REFUSED: the map rectangle must be 1 to {LARGEST_MAP_SIDE} cells on each side. Ask for a smaller one."


def things_by_label(cells):
    grouped = {}
    for cell in cells:
        for thing in cell.get("things", []):
            if not is_background_thing(thing):
                grouped.setdefault(strip_markup(thing["label"]), []).append((cell["x"], cell["z"]))
    return grouped


def describe_thing_cells(label, positions):
    shown = " ".join(f"({x},{z})" for x, z in positions[:MOST_CELLS_LISTED_PER_THING])
    hidden = len(positions) - MOST_CELLS_LISTED_PER_THING
    return f"  {label}: {shown}" + (f" and {hidden} more" if hidden > 0 else "")


def format_map(x, z, width, height, cells, pawns):
    last_x = x + width - 1
    last_z = z + height - 1
    inside = [pawn for pawn in pawns if x <= pawn["x"] <= last_x and z <= pawn["z"] <= last_z]
    pawn_kind_at = {}
    for kind in PAWN_KINDS_LOWEST_FIRST:
        for pawn in inside:
            if pawn["kind"] == kind:
                pawn_kind_at[(pawn["x"], pawn["z"])] = kind
    cell_at = {(cell["x"], cell["z"]): cell for cell in cells}
    tens, ones = ruler_lines(x, width)
    lines = [f"map x {x}..{last_x}, z {z}..{last_z}. North is up, east is right.", "    " + tens, "    " + ones]
    for row_z in range(last_z, z - 1, -1):
        row = ""
        for column_x in range(x, last_x + 1):
            cell = cell_at.get((column_x, row_z))
            row += cell_symbol(cell, pawn_kind_at.get((column_x, row_z))) if cell else " "
        lines.append(f"{row_z:3} {row}")
    lines += ["    " + ones, "    " + tens, MAP_LEGEND]
    lines.append("pawns here:" if inside else "no pawns here")
    for pawn in inside:
        lines.append(f"  {pawn['kind']} {pawn['name']} ({pawn['x']},{pawn['z']}): {pawn.get('job')}")
    outside = len(pawns) - len(inside)
    if outside:
        noun = "pawn" if outside == 1 else "pawns"
        lines.append(f"{outside} more {noun} outside this rectangle: ./game animals lists them with distances.")
    grouped = things_by_label(cells)
    lines.append("things (grass, motes and filth left out):" if grouped else "no things here")
    for label, positions in grouped.items():
        lines.append(describe_thing_cells(label, positions))
    return "\n".join(lines)


def read_map(words):
    if len(words) != 4:
        raise WrongUsage()
    x, z, width, height = (int(word) for word in words)
    refusal = map_rect_refusal(width, height)
    if refusal:
        return refusal
    cells = []
    offset = 0
    for _ in range(10):
        cells_reply = call_game_tool_json(
            "rimworld_rimworld_get_cells_info",
            {"x": x, "z": z, "width": width, "height": height, "offset": offset},
        )
        if "cells" not in cells_reply:
            return "NO MAP: " + str(cells_reply.get("message"))
        cells.extend(cells_reply["cells"])
        offset = cells_reply.get("page", {}).get("nextOffset")
        if offset is None:
            break
    grid_reply = call_game_tool_json(
        "rimworld_colony_map_grid",
        {"minX": x, "minZ": z, "maxX": x + width - 1, "maxZ": z + height - 1},
    )
    return format_map(x, z, width, height, cells, grid_reply.get("pawns", []))


def shrink_screenshot_to_screen_points(path):
    width, height = remembered_screen_size(fetch_ui_surfaces())
    if not width:
        return path, None
    os.makedirs(SCREENS_FOLDER, exist_ok=True)
    target = os.path.join(SCREENS_FOLDER, time.strftime("look-%H%M%S.png"))
    subprocess.run(
        ["sips", "--resampleHeightWidth", str(height), str(width), path, "--out", target],
        check=True,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
    )
    older = sorted(
        (os.path.join(SCREENS_FOLDER, name) for name in os.listdir(SCREENS_FOLDER) if name.startswith("look-")),
        key=os.path.getmtime,
    )
    for stale in older[:-KEPT_SCREENSHOTS]:
        os.remove(stale)
    return target, (width, height)


def take_look(words):
    if not words:
        reply = call_game_tool_json("rimworld_rimworld_take_screenshot", {"includeTargets": False})
        path, size = shrink_screenshot_to_screen_points(reply["path"])
        if not size:
            return f"SCREENSHOT {path}\nRead this PNG file to see the whole screen."
        return (
            f"SCREENSHOT {path} ({size[0]}x{size[1]} pixels)\n"
            "Read this PNG file to see the whole screen. A pixel (x,y) in this picture is the screen point (x,y): "
            "./game press x,y clicks the button there, and ./game ui lists the buttons as {\"x,y\": \"name\"}. "
            "The game is not paused or changed."
        )
    if len(words) != 4:
        raise WrongUsage()
    x, z, width, height = (int(word) for word in words)
    reply = call_game_tool_json(
        "rimworld_rimworld_screenshot_cell_rect",
        {"x": x, "z": z, "width": width, "height": height, "paddingCells": 0, "includeTargets": False},
    )
    pixels_per_cell = round(reply["clipRect"]["width"] / width)
    return f"SCREENSHOT {reply['path']}\n" + cell_image_note(x, z, width, height, pixels_per_cell)


def fetch_ui_surfaces(call_tool=None):
    call_tool = call_tool or call_game_tool_json
    surfaces = []
    offset = 0
    for _ in range(20):
        layout = call_tool(UI_LAYOUT_TOOL, {"offset": offset})
        surfaces.extend(layout.get("surfaces", []))
        next_offset = layout.get("page", {}).get("nextOffset")
        if next_offset is None:
            break
        offset = next_offset
    return surfaces


def collect_ui_elements(surfaces=None):
    elements = []
    for surface in surfaces if surfaces is not None else fetch_ui_surfaces():
        for element in surface.get("elements", []):
            elements.append((surface.get("label"), element))
    return elements


def screen_size_from_surfaces(surfaces):
    width = 0
    height = 0
    for surface in surfaces:
        rect = surface.get("screenRect") or {}
        width = max(width, rect.get("x", 0) + rect.get("width", 0))
        height = max(height, rect.get("y", 0) + rect.get("height", 0))
    return int(width), int(height)


def remembered_screen_size(surfaces):
    width, height = screen_size_from_surfaces(surfaces)
    if os.path.exists(SCREEN_SIZE_FILE):
        old_width, old_height = (int(part) for part in open(SCREEN_SIZE_FILE).read().split())
        if old_width >= width and old_height >= height:
            return old_width, old_height
    if width and height:
        os.makedirs(os.path.dirname(SCREEN_SIZE_FILE), exist_ok=True)
        with open(SCREEN_SIZE_FILE, "w") as output:
            output.write(f"{width} {height}")
    return width, height


def usable_buttons(elements):
    return [
        (surface, element)
        for surface, element in elements
        if element.get("actionable") and not element.get("disabled") and element.get("label")
    ]


def rect_centre(rect):
    return round(rect["x"] + rect["width"] / 2), round(rect["y"] + rect["height"] / 2)


def ui_button_map(elements):
    button_map = {}
    ordered = sorted(
        usable_buttons(elements),
        key=lambda pair: (pair[1]["screenRect"]["y"], pair[1]["screenRect"]["x"]),
    )
    for _, element in ordered:
        x, y = rect_centre(element["screenRect"])
        key = f"{x},{y}"
        button_map[key] = f"{button_map[key]} / {element['label']}" if key in button_map else element["label"]
    return button_map


def describe_main_tabs():
    tabs = call_game_tool_json("rimworld_rimworld_list_main_tabs", {}).get("tabs", [])
    names = [str(tab.get("label")) for tab in tabs if tab.get("visible") and not tab.get("disabled")]
    return "Bottom bar tabs (open one with ./game open-tab <name>): " + ", ".join(names)


def describe_ui():
    button_map = ui_button_map(collect_ui_elements())
    tabs_line = describe_main_tabs()
    if not button_map:
        return "no clickable buttons on screen except the bottom bar.\n" + tabs_line
    lines = ["Each key is the screen point (x,y) to click, as in the picture from ./game look. Click one with ./game press x,y", "{"]
    entries = list(button_map.items())
    for index, (key, label) in enumerate(entries):
        lines.append(f"  {json.dumps(key)}: {json.dumps(label)}" + ("," if index < len(entries) - 1 else ""))
    lines.append("}")
    lines.append(tabs_line)
    return "\n".join(lines)


def pick_ui_elements(elements, label):
    wanted = label.lower()
    usable = usable_buttons(elements)
    exact = [pair for pair in usable if pair[1]["label"].lower() == wanted]
    if exact:
        return exact
    return [pair for pair in usable if wanted in pair[1]["label"].lower()]


def pick_ui_element_at(elements, x, y):
    covering = []
    for surface, element in usable_buttons(elements):
        rect = element.get("screenRect")
        if not rect:
            continue
        if rect["x"] <= x <= rect["x"] + rect["width"] and rect["y"] <= y <= rect["y"] + rect["height"]:
            covering.append((rect["width"] * rect["height"], surface, element))
    if not covering:
        return None
    covering.sort(key=lambda item: item[0])
    return covering[0][1], covering[0][2]


def parse_point(words):
    match = re.fullmatch(r"\s*(\d+)\s*[, ]\s*(\d+)\s*", " ".join(words))
    if not match:
        return None
    return int(match.group(1)), int(match.group(2))


def click_ui_element(surface, element):
    reply = call_game_tool_json("rimworld_rimworld_click_ui_target", {"targetId": element["targetId"]})
    call_game_tool_json("rimworld_rimworld_pause_game", {})
    return f"clicked '{element['label']}' in [{surface}]: success {reply.get('success')}. Game paused. Run ./game look to see the result."


def press_ui_button(words):
    elements = collect_ui_elements()
    point = parse_point(words)
    if point:
        found = pick_ui_element_at(elements, point[0], point[1])
        if not found:
            return f"NO BUTTON at ({point[0]},{point[1]}). Run ./game ui to list the buttons and their points."
        return click_ui_element(*found)
    label = " ".join(words)
    matches = pick_ui_elements(elements, label)
    if not matches:
        return f"NO BUTTON named '{label}' is clickable now. Run ./game ui to list the buttons on screen, or ./game open-tab <name> first."
    if len(matches) > 1:
        names = "; ".join(f"{element['label']} [{surface}]" for surface, element in matches)
        return f"{len(matches)} buttons match '{label}': {names}. Use a longer part of the label, or a point from ./game ui."
    return click_ui_element(*matches[0])


def press_key(words):
    if not words:
        raise WrongUsage()
    key = words[0]
    arguments = {"key": key}
    if len(words) > 1:
        arguments["modifiers"] = words[1]
    reply = call_game_tool_json("rimworld_rimworld_press_key", arguments)
    note = ""
    if key.lower() in ("escape", "esc"):
        note = " With nothing open, Escape opens the game menu: run ./game ui-reset if unsure."
    return f"pressed {key}: success {reply.get('success')}.{note}"


def open_tab(name):
    tabs = call_game_tool_json("rimworld_rimworld_list_main_tabs", {}).get("tabs", [])
    matching = [tab for tab in tabs if name.lower() in str(tab.get("label")).lower()]
    if not matching:
        return "NO TAB named '" + name + "'. Tabs: " + ", ".join(str(tab.get("label")) for tab in tabs)
    chosen = matching[0]
    call_game_tool_json("rimworld_rimworld_open_main_tab", {"mainTabId": chosen["targetId"]})
    call_game_tool_json("rimworld_rimworld_pause_game", {})
    return f"opened the {chosen['label']} tab and paused the game. Run ./game look to see it, ./game ui for its buttons, ./game ui-reset to close it."


def click_command(words):
    draft = "--draft" in words
    words = [word for word in words if word != "--draft"]
    if len(words) < 3:
        raise WrongUsage()
    label = words[3] if len(words) > 3 else None
    return click_cell_menu(words[0], int(words[1]), int(words[2]), label, draft)


def gizmo_command(words):
    if len(words) < 2:
        raise WrongUsage()
    return press_gizmo(words[0], words[1])


def press_command(words):
    if not words:
        raise WrongUsage()
    return press_ui_button(words)


def open_tab_command(words):
    if not words:
        raise WrongUsage()
    return open_tab(" ".join(words))


@dataclass(frozen=True)
class Command:
    run: Callable[[list[str]], str]
    words: str
    purpose: str


COMMANDS = {
    "status": Command(lambda words: describe_status(), "", "one read: tick, then food, mood, job and wounds of every colonist, hostiles, letters, alerts"),
    "animals": Command(lambda words: describe_animals_and_hostiles(), "", "every animal and hostile, nearest first"),
    "map": Command(read_map, "<x> <z> <w> <h>", "a map rectangle as text; x,z is the south-west corner, each side 1 to 32"),
    "look": Command(take_look, "[<x> <z> <w> <h>]", "a screenshot of the whole screen, or of a map rectangle about 40 wide at most"),
    "ui": Command(lambda words: describe_ui(), "", "the buttons on screen as {\"x,y\": \"name\"}, and the bottom bar tabs"),
    "press": Command(press_command, '<x,y> | "<label>"', "click a button by its point or label, both from ./game ui"),
    "key": Command(press_key, "<KeyName> [modifiers]", "press a key, e.g. Escape or Space"),
    "open-tab": Command(open_tab_command, "<name>", "open a bottom bar tab, e.g. Work, Research, Architect, Animals"),
    "click": Command(click_command, "<pawn> <x> <z> [label] [--draft]", "right-click a cell: list the menu, or choose an option by label"),
    "gizmo": Command(gizmo_command, "<pawn> <label>", 'press a button under the selected pawn, e.g. "Fire at will"'),
    "ui-reset": Command(lambda words: reset_ui(), "", "close a stuck menu, drop an armed designator, close a tab, pause"),
    "list": Command(list_tools, "[word]", "every game tool, or only those containing the word"),
}


def command_usage(name, command):
    return " ".join(part for part in ("./game", name, command.words) if part)


def usage_text():
    lines = ["usage:"]
    for name, command in COMMANDS.items():
        lines.append(f"  {command_usage(name, command):<46} {command.purpose}")
    lines.append(f"  {'./game <tool> [json]':<46} call a game tool by its full name; put \"timeoutMs\" in the json for a long call")
    return "\n".join(lines)


def call_tool_by_name(tool, words):
    arguments = parse_arguments(words[0] if words else "{}")
    refusal = long_run_refusal(tool, arguments) or refusal_for(tool, arguments)
    arguments = with_safe_run_limit(tool, arguments)
    if refusal:
        print(refusal, file=sys.stderr)
        sys.exit(3)
    text = call_game_tool(tool, arguments)
    print(text)
    if tool in TIME_TOOLS:
        print(describe_state(), file=sys.stderr)
    if tool == LOAD_TOOL:
        try:
            loaded = json.loads(text).get("success")
        except json.JSONDecodeError:
            loaded = False
        if loaded:
            use_up_load_permission()


def main():
    if len(sys.argv) < 2:
        print(usage_text())
        sys.exit(1)
    name, words = sys.argv[1], sys.argv[2:]
    command = COMMANDS.get(name)
    if command is None:
        call_tool_by_name(name, words)
        return
    try:
        text = command.run(words)
    except WrongUsage:
        print(f"usage: {command_usage(name, command)}   {command.purpose}")
        sys.exit(1)
    print(text)
    if text.startswith("REFUSED"):
        sys.exit(3)


if __name__ == "__main__":
    main()
