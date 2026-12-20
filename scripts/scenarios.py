"""Make the saves run_game.py plays, each from a fresh debug colony, one save for each seed: raid and fire scenarios for --scenario, and plain starts for long runs."""

import argparse
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import game
import run_game

START_DEBUG_GAME_TOOL = "rimworld_rimworld_start_debug_game_ready"
GO_TO_MAIN_MENU_TOOL = "rimworld_rimworld_go_to_main_menu"
EXECUTE_DEBUG_ACTION_TOOL = "rimworld_rimworld_execute_debug_action"
APPLY_DESIGNATOR_TOOL = "rimworld_rimworld_apply_architect_designator"
LIST_DESIGNATORS_TOOL = "rimworld_rimworld_list_architect_designators"
SPAWN_THING_TOOL = "rimworld_rimworld_spawn_thing"
LIST_PAWNS_TOOL = "rimworld_rimworld_list_pawns"
WALL_DESIGNATOR = "architect-designator:structure:build-wall"
ZONE_CATEGORY = "architect-category:zone"
CLEAR_HOME_AREA_LABEL = "Clear home area"
RAID_POINTS = 60
RAID_DEBUG_ACTION = f"Actions\\Execute raid with points...\\{RAID_POINTS} points"
HUT_SIDE = 5
CELLS_FROM_THE_COLONIST_TO_THE_HUT = 6
CELLS_OF_HOME_AREA_CLEARED_AROUND_THE_HUT = 8
CHUNK_MS_WHILE_THE_THREAT_ARRIVES = 5000
MOST_CHUNKS_FOR_THE_THREAT_TO_ARRIVE = 12
KINDS = ("raid", "fire", "start")


def start_debug_colony(call_tool):
    if game.game_is_loaded(call_tool(game.LIST_COLONISTS_TOOL, {})):
        run_game.require_success(call_tool(GO_TO_MAIN_MENU_TOOL, {}), "going to the main menu")
    arguments = {"readiness": "visual", "pauseIfNeeded": True, "timeoutMs": 120000}
    run_game.require_success(call_tool(START_DEBUG_GAME_TOOL, arguments), "starting a debug colony")
    run_game.wait_for_colonist_then_pause(call_tool)


def spot_near(call_tool, designator, cell, width=1, height=1, stuff=None, first_offset=2):
    """The first spot east of a cell where the game accepts every cell of a designator: the arguments that place it, and its cells."""
    for offset in range(first_offset, 40):
        arguments = {"designatorId": designator, "x": cell["x"] + offset, "z": cell["z"], "width": width, "height": height, "keepSelected": False}
        if stuff:
            arguments["stuffDefName"] = stuff
        trial = call_tool(APPLY_DESIGNATOR_TOOL, {**arguments, "dryRun": True})
        if trial.get("acceptedCellCount") == width * height:
            return arguments, [(arguments["x"] + east, arguments["z"] + north) for north in range(height) for east in range(width)]
    raise SystemExit(f"STOPPED: no room for a {width}x{height} {designator} east of ({cell['x']},{cell['z']})")


def play_until_the_state_shows(call_tool, what, shows):
    run_game.remove_state_file(run_game.STATE_FILE_PATH)
    for _ in range(MOST_CHUNKS_FOR_THE_THREAT_TO_ARRIVE):
        run_game.require_success(call_tool(game.PLAY_FOR_TOOL, {"durationMs": CHUNK_MS_WHILE_THE_THREAT_ARRIVES, "speed": "Normal"}), "playing")
        state = run_game.read_state_file(run_game.STATE_FILE_PATH)
        if state and "activeThreats" not in state:
            raise SystemExit(f"STOPPED: {run_game.STATE_FILE_PATH} has no threat counts, so the game runs an older mod build; scripts/verify.py restarts it on the current build")
        if state and shows(state):
            return state
    raise SystemExit(f"STOPPED: {what} did not show in {run_game.STATE_FILE_PATH} within {MOST_CHUNKS_FOR_THE_THREAT_TO_ARRIVE} plays")


def free_hostiles(call_tool):
    pawns = call_tool(LIST_PAWNS_TOOL, {"role": "hostile"}).get("pawns", [])
    return [pawn for pawn in pawns if not pawn.get("heldBy") and not pawn.get("downed")]


def make_raid_save(call_tool, save_name):
    """A fresh debug colony with a raid of 60 points just arrived on the map, saved before the raiders reach the colonists. The raiders are the hostiles that came with the raid, so insects asleep in a hive stay out of the list."""
    start_debug_colony(call_tool)
    hostiles_before_the_raid = {pawn["pawnId"] for pawn in free_hostiles(call_tool)}
    run_game.require_success(call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": RAID_DEBUG_ACTION}), "starting a raid")
    play_until_the_state_shows(call_tool, "a hostile threat", lambda state: state["activeThreats"] > 0)
    run_game.require_success(call_tool(run_game.SAVE_TOOL, {"saveName": save_name}), f"saving {save_name}")
    raiders = [pawn for pawn in free_hostiles(call_tool) if pawn["pawnId"] not in hostiles_before_the_raid]
    return {"save": save_name, "raiders": [{"name": pawn["name"], "kind": pawn["kindDef"], "pawnId": pawn["pawnId"]} for pawn in raiders]}


def hut_cells(corner):
    """The walls and the door of a hut whose south-west corner is the given cell: the door sits in the middle of the west wall."""
    x, z = corner
    door = (x, z + HUT_SIDE // 2)
    ring = [(x + east, z + north) for north in range(HUT_SIDE) for east in range(HUT_SIDE) if east in (0, HUT_SIDE - 1) or north in (0, HUT_SIDE - 1)]
    return [cell for cell in ring if cell != door], door


def clear_home_area_around(call_tool, corner):
    designators = call_tool(LIST_DESIGNATORS_TOOL, {"categoryId": ZONE_CATEGORY}).get("designators", [])
    clear_home = next((designator["id"] for designator in designators if designator.get("label") == CLEAR_HOME_AREA_LABEL), None)
    if clear_home is None:
        raise SystemExit(f"STOPPED: the zone designators have no '{CLEAR_HOME_AREA_LABEL}'")
    margin = CELLS_OF_HOME_AREA_CLEARED_AROUND_THE_HUT
    arguments = {"designatorId": clear_home, "x": corner[0] - margin, "z": corner[1] - margin, "width": HUT_SIDE + 2 * margin, "height": HUT_SIDE + 2 * margin, "keepSelected": False}
    run_game.require_success(call_tool(APPLY_DESIGNATOR_TOOL, arguments), "clearing the home area around the hut")


def spawn_hut(call_tool, colonists):
    """A hut built at once 6 cells east of the first colonist, on cells where no colonist stands. Returns its south-west corner, its walls and its door."""
    standing = {(colonist["position"]["x"], colonist["position"]["z"]) for colonist in colonists.values()}
    _, cells = spot_near(call_tool, WALL_DESIGNATOR, colonists[sorted(colonists)[0]]["position"], width=HUT_SIDE, height=HUT_SIDE, stuff="WoodLog", first_offset=CELLS_FROM_THE_COLONIST_TO_THE_HUT)
    if standing & set(cells):
        raise SystemExit(f"STOPPED: a colonist stands where the hut goes: {sorted(standing & set(cells))}")
    corner = cells[0]
    walls, door = hut_cells(corner)
    for x, z in walls:
        run_game.require_success(call_tool(SPAWN_THING_TOOL, {"defName": "Wall", "x": x, "z": z}), f"spawning a wall at ({x},{z})")
    run_game.require_success(call_tool(SPAWN_THING_TOOL, {"defName": "Door", "x": door[0], "z": door[1]}), f"spawning a door at {door}")
    return corner, walls, door


def make_fire_save(call_tool, save_name):
    """A fresh debug colony with three walls of a wooden hut on fire, 6 cells east of a colonist and outside the home area, so the game's own firefighting work leaves it alone and the fire still burns at the 3-hour limit."""
    start_debug_colony(call_tool)
    colonists = {colonist["name"]: colonist for colonist in game.living_colonists(call_tool(game.LIST_COLONISTS_TOOL, {}))}
    corner, walls, _ = spawn_hut(call_tool, colonists)
    clear_home_area_around(call_tool, corner)
    burning = [walls[0], walls[len(walls) // 2], walls[-1]]
    for x, z in burning:
        run_game.require_success(call_tool(SPAWN_THING_TOOL, {"defName": "Fire", "x": x, "z": z}), f"starting a fire at ({x},{z})")
    play_until_the_state_shows(call_tool, "a burning cell", lambda state: state["burningCells"] > 0)
    run_game.require_success(call_tool(run_game.SAVE_TOOL, {"saveName": save_name}), f"saving {save_name}")
    return {"save": save_name, "colonists": sorted(colonists), "hutCenter": (corner[0] + HUT_SIDE // 2, corner[1] + HUT_SIDE // 2), "litWalls": burning}


def make_start_save(call_tool, save_name):
    """A fresh debug colony saved before any time passes, the start of a long run such as the year a release run plays."""
    start_debug_colony(call_tool)
    colonists = game.living_colonist_names(call_tool(game.LIST_COLONISTS_TOOL, {}))
    run_game.require_success(call_tool(run_game.SAVE_TOOL, {"saveName": save_name}), f"saving {save_name}")
    return {"save": save_name, "colonists": colonists}


MAKERS = {"raid": make_raid_save, "fire": make_fire_save, "start": make_start_save}


def replacing_the_game_refusal(call_tool):
    if os.path.exists(game.LOAD_PERMISSION_FILE) or os.environ.get("GAME_FORCE_LOAD") == "1":
        return None
    living = game.living_colonist_names(call_tool(game.LIST_COLONISTS_TOOL, {}))
    if not living:
        return None
    return (
        "REFUSED: making scenario saves replaces the running game, and " + ", ".join(living) + " is alive. "
        f"The person running this script allows it by creating {game.LOAD_PERMISSION_FILE} or setting GAME_FORCE_LOAD=1."
    )


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("kinds", nargs="+", choices=KINDS, help="the scenarios to make")
    parser.add_argument("--seeds", type=int, default=3, help="how many saves of each scenario, each from its own debug colony and map")
    arguments = parser.parse_args()
    call_tool = game.call_game_tool_json
    refusal = replacing_the_game_refusal(call_tool)
    if refusal:
        raise SystemExit(refusal)
    game.use_up_load_permission()
    run_game.set_mod_switches(call_tool, False, None)
    print("turned the AI minds off, so the saves hold no mind memories; run_game.py turns them on for each run", flush=True)
    for seed in range(1, arguments.seeds + 1):
        for kind in arguments.kinds:
            made = MAKERS[kind](call_tool, f"scenario-{kind}-{seed}")
            print(f"made {made}", flush=True)


if __name__ == "__main__":
    main()
