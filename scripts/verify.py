"""Verify a change in a live RimWorld: build, run the game on the current DLL, play a scripted check against a fake model, write a verdict."""

import argparse
import itertools
import json
import os
import re
import subprocess
import sys
import time
import urllib.request
import xml.etree.ElementTree as ElementTree
from dataclasses import dataclass, field
from typing import Callable

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import game
import run_game
import scenarios
from fake_model import FakeModel

GAME_DLL_PATH = os.path.join(game.PROJECT_FOLDER, "mods", "ColonyAgents", "1.7", "Assemblies", "ColonyAgents.Game.dll")
BUILD_SCRIPT_PATH = os.path.join(game.PROJECT_FOLDER, "mods", "ColonyAgents", "build.sh")
VERDICTS_FOLDER = os.path.join(run_game.COLONY_AGENTS_FOLDER, "verify")
MODEL_OVERRIDE_PATH = os.path.join(run_game.COLONY_AGENTS_FOLDER, "model-override.conf")
GAME_PROCESS_NAME = "RimWorld"
STEAM_PROCESS_NAME = "steam_osx"
SECONDS_FOR_STEAM_TO_SIGN_IN = 40
GAME_MODS_FOLDER = os.path.join(
    os.path.expanduser("~"), "Library", "Application Support", "Steam", "steamapps", "common", "RimWorld", "RimWorld.app", "Mods"
)
MODS_A_CHECK_NEEDS = ("ColonyAgents", "RimBridgeServer")
SAVES_FOLDER = os.path.join(os.path.expanduser("~"), "Library", "Application Support", "RimWorld", "Saves")
MINDS_COMPONENT_CLASS = "ColonyAgents.Game.MindsComponent"
DEV_MODE_OFF, DEV_MODE_ON = "<devMode>False</devMode>", "<devMode>True</devMode>"
MASTER_VOLUME = re.compile(r"<volumeMaster>[^<]*</volumeMaster>")
MASTER_VOLUME_MUTED = "<volumeMaster>0</volumeMaster>"
AUTOMATIC_PAUSE = re.compile(r"<automaticPauseMode>[^<]*</automaticPauseMode>")
SEARCH_DEBUG_ACTIONS_TOOL = "rimworld_rimworld_search_debug_actions"
EXECUTE_DEBUG_ACTION_TOOL = "rimworld_rimworld_execute_debug_action"
SET_DRAFT_TOOL = "rimworld_rimworld_set_draft"
SPAWN_THING_TOOL = "rimworld_rimworld_spawn_thing"
SELECT_PAWN_TOOL = "rimworld_rimworld_select_pawn"
SELECTED_PAWN_INVENTORY_TOOL = "rimworld_rimworld_get_selected_pawn_inventory_state"
RIGHT_CLICK_TOOL = "rimworld_rimworld_right_click_cell"
EXECUTE_MENU_OPTION_TOOL = "rimworld_rimworld_execute_context_menu_option"
FIND_CELL_NEAR_TOOL = "rimworld_rimworld_find_random_cell_near"
CLOSE_MENU_TOOL = "rimworld_rimworld_close_context_menu"
LIST_LOGS_TOOL = "rimworld_rimbridge_list_logs"
LOG_ENTRIES_PER_PAGE = 1000
OPEN_INSPECT_TAB_TOOL = "rimworld_rimworld_open_inspect_tab"
UI_LAYOUT_TOOL = "rimworld_rimworld_get_ui_layout"
MIND_TAB_ID = "ITab_Pawn_Mind"
GOD_MODE_TOOL = "rimworld_rimworld_set_god_mode"
APPLY_DESIGNATOR_TOOL = "rimworld_rimworld_apply_architect_designator"
PAWN_STATUS_TOOL = "rimworld_colony_pawn_status"
PAWN_DETAILS_TOOL = "rimworld_rimworld_get_pawn_details"
SET_WORK_PRIORITY_TOOL = "rimworld_colony_set_work_priority"
STEP_TICKS_TOOL = "rimworld_rimworld_step_game_ticks"
TICKS_UNTIL_MINDS_SEED_PRIORITIES = 61
MOST_CHUNKS_UNTIL_IDLE = 12
NEAREST_FIT = re.compile(r"nearest cell where it fits is \((-?\d+),(-?\d+)\)")
PLANT_WORK = ("Growing", "PlantCutting")
ROWS_SEARCHED_FOR_A_GROWING_STRIP = (3, -3, 6, -6, 9, -9, 12, -12, 15, -15)
CELLS_SEARCHED_ALONG_A_ROW = tuple(offset for distance in range(2, 40) for offset in (distance, -distance))
DESTROY_ANIMALS_THAT_GRAZE = ("Actions\\Destroy player animals", "Actions\\Destroy factionless animals")
DESTROY_THINGS_ON_A_CELL = "Actions\\T: Destroy"
BED_DESIGNATOR = "architect-designator:furniture:build-bed"
CAMPFIRE_DESIGNATOR = "architect-designator:temperature:build-campfire"
GROWING_ZONE_DESIGNATOR = "architect-designator:zone:highlight-designator-zoneadd-growing"
GROW_TO_MATURITY = "Actions\\T: Grow plant to maturity"
STOCKPILE_DESIGNATOR = "architect-designator:zone:highlight-designator-zoneaddstockpile-resources"
STOVE_DESIGNATOR = "architect-designator:production:build-fueledstove"
WALL_DESIGNATOR = "architect-designator:structure:build-wall"
ADD_BILL_TOOL = "rimworld_colony_add_bill"
LIST_ZONES_TOOL = "rimworld_rimworld_list_zones"
WORK_THAT_CHANGES_THE_COLONY = ("Construction", "Cooking", "Growing", "PlantCutting")
COLONY_VIEW_HEADING = "The colony, nearest to me first:"
COLONY_VIEW_MOST_CHARACTERS = 2000
FLOOR_DESIGNATOR = "architect-designator:floors:build-concrete"
SOIL_PATCH = re.compile(r"Fertile soil: \((\d+),(\d+)\) to \((\d+),(\d+)\)")
MADE_ZONE = re.compile(r"made (.+?), a ")
FEWEST_CELLS_A_SOIL_PATCH_FARMS = 32
CELLS_INFO_TOOL = "rimworld_rimworld_get_cells_info"
PLANNED_PREFIXES = ("Blueprint_", "Frame_")
WORK_THAT_TOUCHES_BLUEPRINTS = ("Construction", "Hauling")
ROOM_DOOR = re.compile(r"door at \((\d+),(\d+)\)")
BIGGER_ROOM = re.compile(r"build_room (?P<x>-?\d+) (?P<z>-?\d+) (?P<width>\d+) (?P<depth>\d+)(?: (?P<material>[a-z][a-z ]*))?$")
WALLS_AROUND_A_3_BY_3_ROOM = 15
BUTCHER_SPOT_DESIGNATOR = "architect-designator:production:build-butcherspot"
LIST_BILLS_TOOL = "rimworld_colony_list_bills"
CLICK_CELL_TOOL = "rimworld_rimworld_click_cell"
SET_DEBUG_SETTING_TOOL = "rimworld_rimworld_set_debug_setting"
ROOF_DEBUG_ACTION = "Actions\\Edit roof (rect)...\\Constructed roof"
FINISH_ALL_RESEARCH = "Actions\\Finish All Research"
MAX_ALL_SKILLS = "Actions\\T: Max All Skills"
TELEPORT = "Actions\\T: Teleport"
WHERE_YOU_STAND_IN_THE_HUT = "Where you stand: indoors, in a room of 9 cells at "
UNLIMITED_POWER = "Settings\\Unlimited Power"
TAILORING_BENCH_DESIGNATOR = "architect-designator:production:build-handtailoringbench"
PARKA_RECIPE = "Make_Apparel_Parka"
HEAT_CHECK_SAVE = "check-heat-and-clothing"
GOAL_STATE_START_SAVE = "check-goal-state-start"
KILL = "Actions\\T: Kill"
HUNGER_CATEGORIES = ("Fed", "Hungry", "UrgentlyHungry", "Starving")
TICKS_BETWEEN_STATE_WRITES = 250
RESEARCH_HEADING = "Research:"
OPEN_PROJECT = re.compile(r"^    (.+?) (\d+)(?::|$)")
LOCKED_PROJECT = "fabrication"
OTHERS_PROJECTS_HEADING = "Projects other colonists placed in the last day, newest first:"
WORK_PRIORITIES_HEADING = "My work priorities"
MIND_TAB_DECISIONS_HEADING = "Decisions, newest first"
MIND_TAB_ROW_HEADER = re.compile(r"^Day \d+, \d+h   ")
PLAY_CHUNK_MS = 15000
SECONDS_TO_WAIT_FOR_THE_BRIDGE = 120
MOD_NAME_IN_STACK_TRACES = "ColonyAgents"
RESEARCH_BENCH_DESIGNATOR = "architect-designator:production:build-simpleresearchbench"
FAST_RESEARCH = "Settings\\Fast Research"
WANDERER_JOINS = "Actions\\Generate quest...\\WandererJoins\\35 points"
LIST_LETTERS_TOOL = "rimworld_rimworld_list_letters"
JOINER_LETTER_DEF = "AcceptJoiner"
RESEARCH_DIALOG_TYPE = "Verse.Dialog_NodeTree"
TICKS_A_JOINER_LETTER_WAITS = 60000
MOST_CHUNKS_UNTIL_RESEARCH_FINISHES = 8
MOST_SUPERFAST_CHUNKS_UNTIL_A_LETTER_EXPIRES = 60


@dataclass
class Step:
    name: str
    passed: bool
    detail: str


@dataclass
class CheckRecord:
    steps: list[Step] = field(default_factory=list)

    def expect(self, name, passed, detail):
        self.steps.append(Step(name, bool(passed), detail))
        print(("PASS " if passed else "FAIL ") + name + ": " + detail, flush=True)
        return passed

    @property
    def passed(self):
        return bool(self.steps) and all(step.passed for step in self.steps)


def game_is_stale(game_started_at, dll_modified_at):
    return game_started_at is None or game_started_at < dll_modified_at


def mod_errors(log_entries):
    return [
        entry["Message"]
        for entry in log_entries
        if entry.get("Level") in ("error", "fatal")
        and MOD_NAME_IN_STACK_TRACES in (entry.get("Message", "") + entry.get("StackTrace", ""))
    ]


def mind_pawn_ids_in_save(save_root):
    component = next((element for element in save_root.iter("li") if element.get("Class") == MINDS_COMPONENT_CLASS), None)
    if component is None:
        raise SystemExit(f"STOPPED: the save has no {MINDS_COMPONENT_CLASS}")
    return {int(pawn_id.text) for pawn_id in component.iterfind("minds/li/pawnId")}


def mind_tab_labels(ui_layout):
    for surface in ui_layout.get("surfaces", []):
        labels = [element["label"] for element in surface.get("elements", []) if element.get("kind") == "label" and element.get("label")]
        if MIND_TAB_DECISIONS_HEADING in labels:
            return labels
    return []


def mind_tab_rows(labels):
    """Split the labels under the decisions heading into rows: a header, a result, and a quoted thought when there is one."""
    rows = []
    for label in labels[labels.index(MIND_TAB_DECISIONS_HEADING) + 1 :] if MIND_TAB_DECISIONS_HEADING in labels else []:
        if MIND_TAB_ROW_HEADER.match(label):
            rows.append([label])
        elif rows:
            rows[-1].append(label)
    return rows


def shown_in_mind_tab(decision, row):
    header, result, thought_shown = (row + ["", ""])[:3]
    thought = decision.get("thought") or decision.get("modelSaid") or ""
    return (
        MIND_TAB_ROW_HEADER.sub("", header) == (decision.get("action") or "no action")
        and result.startswith(decision.get("result", ""))
        and thought_shown == (f"\u201c{thought}\u201d" if thought else "")
    )


def decisions_missing_from_mind_tab(decisions, rows):
    """The colonist's logged decisions, oldest first, that the tab's rows, newest first, do not show in the same order."""
    oldest_rows_first = list(reversed(rows))
    return [
        decision
        for index, decision in enumerate(decisions)
        if index >= len(oldest_rows_first) or not shown_in_mind_tab(decision, oldest_rows_first[index])
    ]


def prompt_line(prompt, start):
    return next((line.strip() for line in prompt.split("\n") if line.strip().startswith(start)), None)


def work_priorities_in_prompt(prompt):
    """The colonist's own work priorities as the prompt lists them: a number, 0 for work they are not doing, or "cannot"."""
    lines = prompt.split("\n")
    start = next((index for index, line in enumerate(lines) if line.startswith(WORK_PRIORITIES_HEADING)), None)
    if start is None:
        return {}
    priorities = {}
    for line in lines[start + 1 :]:
        if not line.startswith("  "):
            break
        label, _, work_types = line.strip().partition(": ")
        value = "cannot" if label == "cannot do" else 0 if label == "not doing" else int(label)
        for work_type in work_types.split(", "):
            priorities[work_type] = value
    return priorities


def work_priorities_in_status(status):
    pawn = status["pawns"][0]
    return {**pawn.get("workPriorities", {}), **{work_type: "cannot" for work_type in pawn.get("incapableWork", [])}}


def decisions_without_errors(records):
    return [record for record in records if not record.get("error")]


def prefs_for_checks(prefs_text):
    """Dev mode on, the game muted, and no automatic pause for letters, all left that way after the check."""
    if DEV_MODE_ON not in prefs_text and DEV_MODE_OFF not in prefs_text:
        raise SystemExit(f"STOPPED: {run_game.PREFS_PATH} has no devMode setting to turn on")
    if not MASTER_VOLUME.search(prefs_text):
        raise SystemExit(f"STOPPED: {run_game.PREFS_PATH} has no volumeMaster setting to mute")
    if not AUTOMATIC_PAUSE.search(prefs_text):
        raise SystemExit(f"STOPPED: {run_game.PREFS_PATH} has no automaticPauseMode setting to turn off")
    muted = MASTER_VOLUME.sub(MASTER_VOLUME_MUTED, prefs_text.replace(DEV_MODE_OFF, DEV_MODE_ON))
    return AUTOMATIC_PAUSE.sub(run_game.AUTOMATIC_PAUSE_OFF, muted)


def read_prefs():
    with open(run_game.PREFS_PATH) as prefs_file:
        return prefs_file.read()


def prefs_lack_a_check_setting():
    current = read_prefs()
    return prefs_for_checks(current) != current


def set_prefs_for_checks():
    text = prefs_for_checks(read_prefs())
    with open(run_game.PREFS_PATH, "w") as prefs_file:
        prefs_file.write(text)


def running_game_has_dev_mode():
    reply = game.call_game_tool_json(SEARCH_DEBUG_ACTIONS_TOOL, {"query": "dev mode probe", "limit": 1})
    return reply.get("devModeEnabled") is True


def process_runs(name):
    return subprocess.run(["pgrep", "-x", name], capture_output=True).returncode == 0


def mods_missing_from(mod_folder_names):
    return [name for name in MODS_A_CHECK_NEEDS if name not in mod_folder_names]


def require_the_mods_in_the_game_folder():
    """A game update can leave the app's Mods folder empty; then the bridge never loads and every check times out."""
    present = os.listdir(GAME_MODS_FOLDER) if os.path.isdir(GAME_MODS_FOLDER) else []
    missing = mods_missing_from(present)
    if missing:
        raise SystemExit(f"STOPPED: {GAME_MODS_FOLDER} lacks {', '.join(missing)}; link them there so RimWorld loads them")


def start_steam_hidden():
    """RimWorld loads Workshop mods, Harmony among them, only while Steam runs. Without them the bridge never loads."""
    if process_runs(STEAM_PROCESS_NAME):
        return
    print("starting Steam, hidden: RimWorld needs it for the Workshop mods", flush=True)
    subprocess.run(["open", "-g", "-j", "-a", "Steam"], check=True)
    for _ in range(SECONDS_FOR_STEAM_TO_SIGN_IN):
        time.sleep(1)
        if process_runs(STEAM_PROCESS_NAME):
            break
    else:
        raise SystemExit("STOPPED: Steam did not start, and RimWorld needs it for the Workshop mods")
    time.sleep(SECONDS_FOR_STEAM_TO_SIGN_IN)


def game_process_started_at():
    found = subprocess.run(["pgrep", "-x", GAME_PROCESS_NAME], capture_output=True, text=True)
    process_ids = found.stdout.split()
    if not process_ids:
        return None
    started = subprocess.run(["ps", "-o", "lstart=", "-p", process_ids[0]], capture_output=True, text=True).stdout.strip()
    return time.mktime(time.strptime(started, "%a %b %d %H:%M:%S %Y"))


def gabs_json(tool, arguments):
    body = json.dumps({"jsonrpc": "2.0", "id": 1, "method": "tools/call", "params": {"name": tool, "arguments": arguments}}).encode()
    request = urllib.request.Request(game.GABS_URL, data=body, headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(request, timeout=240) as response:
        result = json.load(response)["result"]
    if "structuredContent" not in result:
        raise SystemExit(f"STOPPED: GABS {tool} gave no structured reply: {json.dumps(result)[:400]}")
    return result["structuredContent"]


def bridge_answers():
    try:
        return "state" in json.loads(game.call_game_tool(game.LIST_COLONISTS_TOOL, {}))
    except (json.JSONDecodeError, OSError, KeyError, TypeError):
        return False


def wait_for_bridge():
    for _ in range(SECONDS_TO_WAIT_FOR_THE_BRIDGE):
        if bridge_answers():
            return
        time.sleep(1)
    raise SystemExit(f"STOPPED: the RimWorld bridge did not answer within {SECONDS_TO_WAIT_FOR_THE_BRIDGE} seconds")


def run_game_on_current_build(profile):
    started_at = game_process_started_at()
    if not game_is_stale(started_at, os.path.getmtime(GAME_DLL_PATH)):
        if not bridge_answers():
            gabs_json("games_connect", {"gameId": game.GAME_ID, "timeout": 60})
        wait_for_bridge()
        if not running_game_has_dev_mode():
            print("restarting RimWorld: the running game has dev mode off", flush=True)
        elif prefs_lack_a_check_setting():
            print(f"restarting RimWorld: {run_game.PREFS_PATH} lacks a check setting, and the game reads it only at start", flush=True)
        else:
            return "the running game already has the current DLL and the check settings"
    elif started_at is not None:
        print("restarting RimWorld: the mod DLL is newer than the running game", flush=True)
    else:
        print("starting RimWorld", flush=True)
    if game_process_started_at() is not None:
        game.post_to_gabs("games_stop", {"gameId": game.GAME_ID})
        while game_process_started_at() is not None:
            time.sleep(1)
    set_prefs_for_checks()
    require_the_mods_in_the_game_folder()
    start_steam_hidden()
    started = gabs_json("games_start", {"gameId": game.GAME_ID, "profile": profile, "timeout": 180})
    if not started.get("gabpConnected") and not started.get("gameStillRunning"):
        raise SystemExit(f"STOPPED: RimWorld did not start: {json.dumps(started)[:400]}")
    wait_for_bridge()
    if not running_game_has_dev_mode():
        raise SystemExit(f"STOPPED: RimWorld started without dev mode although {run_game.PREFS_PATH} turns it on")
    return f"started RimWorld ({profile}) on the current DLL, with dev mode"


class LiveGame:
    """One check's view of the running game: what it does to the game, and what the game wrote since the check began."""

    def __init__(self, call_tool, fake):
        self.call_tool = call_tool
        self.fake = fake
        self.minds_log_offset = run_game.log_size(os.path.join(run_game.COLONY_AGENTS_FOLDER, "minds.jsonl"))
        self.log_sequence = self.latest_log_sequence()
        self.decisions = []

    def log_entries_after(self, sequence):
        """Every log entry after a sequence number, read a page at a time, since one read returns at most a page."""
        entries = []
        while True:
            page = self.call_tool(LIST_LOGS_TOOL, {"afterSequence": sequence, "minimumLevel": "info", "limit": LOG_ENTRIES_PER_PAGE}).get("logs", [])
            entries += page
            if len(page) < LOG_ENTRIES_PER_PAGE:
                return entries
            sequence = max(entry["Sequence"] for entry in page)

    def latest_log_sequence(self):
        return max((entry["Sequence"] for entry in self.log_entries_after(0)), default=0)

    def log_entries_since_start(self):
        return self.log_entries_after(self.log_sequence)

    def new_colony(self):
        scenarios.start_debug_colony(self.call_tool)

    def load(self, save_name):
        run_game.remove_state_file(run_game.STATE_FILE_PATH)
        arguments = {"saveName": save_name, "readiness": "visual", "pauseIfNeeded": True, "timeoutMs": 120000}
        run_game.require_success(self.call_tool(game.LOAD_TOOL, arguments), f"loading {save_name}")
        run_game.wait_for_colonist_then_pause(self.call_tool)
        run_game.wait_for_state_file(run_game.STATE_FILE_PATH)

    def save(self, save_name):
        run_game.require_success(self.call_tool(run_game.SAVE_TOOL, {"saveName": save_name}), f"saving {save_name}")

    def minds_saved_in(self, save_name):
        return mind_pawn_ids_in_save(ElementTree.parse(os.path.join(SAVES_FOLDER, save_name + ".rws")).getroot())

    def set_minds(self, on, call_cap=None):
        run_game.set_mod_switches(self.call_tool, on, call_cap)

    def minds_switch_is_on(self):
        settings = self.call_tool(run_game.GET_MOD_SETTINGS_TOOL, {"modId": run_game.MOD_ID})
        return run_game.setting_value(settings, run_game.PAWN_MINDS_SETTING) is True

    def play(self, chunk_ms=PLAY_CHUNK_MS):
        run_game.dismiss_pausing_windows(self.call_tool)
        run_game.require_success(self.call_tool(game.PLAY_FOR_TOOL, {"durationMs": chunk_ms, "speed": "Normal"}), "playing")
        return self.read_new_decisions()

    def play_until(self, done, most_chunks, chunk_ms=PLAY_CHUNK_MS):
        for _ in range(most_chunks):
            self.play(chunk_ms)
            if done():
                return True
        return done()

    def read_new_decisions(self):
        records, self.minds_log_offset = run_game.read_new_log_records(
            os.path.join(run_game.COLONY_AGENTS_FOLDER, "minds.jsonl"), self.minds_log_offset
        )
        self.decisions.extend(records)
        return records

    def state(self):
        return run_game.read_state_file(run_game.STATE_FILE_PATH)

    def colonists(self):
        return {colonist["name"]: colonist for colonist in game.living_colonists(self.call_tool(game.LIST_COLONISTS_TOOL, {}))}

    def debug_action(self, path, pawn_name):
        run_game.require_success(
            self.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": path, "pawnName": pawn_name}), f"the debug action {path} on {pawn_name}"
        )

    def mod_log_lines(self):
        return [entry.get("Message", "") for entry in self.log_entries_since_start() if "[ColonyAgents]" in entry.get("Message", "")]

    def wait_for_decisions(self, colonists, most_seconds=90):
        """Wait, with the game paused, until each named colonist has a new decision. Return the newest decision of each."""
        newest = {}
        for _ in range(most_seconds):
            for decision in self.read_new_decisions():
                if decision.get("colonist") in colonists:
                    newest[decision["colonist"]] = decision
            if set(newest) >= set(colonists):
                break
            time.sleep(1)
        return newest


def check_smoke(live, record):
    """A fresh colony with minds on asks the fake model and acts on its keep_going answers, with no mod errors."""
    live.new_colony()
    live.set_minds(True)
    live.play_until(lambda: len(decisions_without_errors(live.decisions)) > 0, most_chunks=3)
    answered = decisions_without_errors(live.decisions)
    record.expect("the minds decide", answered, f"{len(answered)} decisions without an error, {len(live.decisions)} in all")
    failed = [decision.get("error") for decision in live.decisions if decision.get("error")]
    record.expect("every call to the model succeeds", not failed, f"{len(failed)} failed" + (f", first: {failed[0]}" if failed else ""))
    record.expect(
        "the decisions were carried out",
        answered and all(decision.get("result", "").startswith("Done") for decision in answered),
        "results: " + ", ".join(sorted({decision.get("result", "") for decision in answered})),
    )


def check_stop_per_save(live, record):
    """Milestone 1.1: a refused key stops the minds only in the game that hit it, and the stop survives save and load."""
    other_save, stopped_save = "verify-stop-per-save-other", "verify-stop-per-save-stopped"
    live.new_colony()
    live.save(other_save)
    live.fake.status_to_answer = 401
    live.set_minds(True)
    stopped = live.play_until(lambda: live.state().get("mindsStoppedBecause"), most_chunks=4)
    reason = live.state().get("mindsStoppedBecause", "")
    record.expect("a refused key stops the minds in this game", stopped and "401" in reason, f"state.json says: {reason!r}")
    record.expect("the switch for every game stays on", live.minds_switch_is_on(), "Let AI minds play the colonists is on")
    live.save(stopped_save)

    live.fake.status_to_answer = 200
    live.load(other_save)
    record.expect("another save starts unstopped", live.state().get("mindsStoppedBecause") == "", f"state.json says: {live.state().get('mindsStoppedBecause')!r}")
    decisions_before = len(decisions_without_errors(live.decisions))
    live.play_until(lambda: len(decisions_without_errors(live.decisions)) > decisions_before, most_chunks=3)
    played = len(decisions_without_errors(live.decisions)) - decisions_before
    record.expect("the minds play in another save", played > 0, f"{played} decisions without an error")

    live.load(stopped_save)
    reason = live.state().get("mindsStoppedBecause", "")
    record.expect("the stop survives save and load", "401" in reason, f"state.json says: {reason!r}")
    requests_before = live.fake.requests_received
    live.play()
    asked = live.fake.requests_received - requests_before
    record.expect("the stopped save asks the model nothing", asked == 0, f"{asked} model requests while stopped")


SECONDS_THE_FAKE_MODEL_THINKS = 30
DAMAGE_UNTIL_DOWN = "Actions\\T: Damage Until Down"
DAMAGE_TO_DEATH = "Actions\\T: Damage To Death"
SAD_WANDER = "Actions\\Mental state...\\Wander_Sad"


def colonists_with_calls_in_flight(live):
    """Play in short steps until every colonist waits for the slow fake model, then leave the game paused."""
    live.fake.seconds_before_answer = SECONDS_THE_FAKE_MODEL_THINKS
    names = sorted(live.colonists())
    live.play_until(lambda: live.fake.colonists_waiting() >= set(names), most_chunks=10, chunk_ms=2000)
    return names


def give_an_equip_order_to_one_of(live, names):
    """Right-click a knife next to the first colonist who can take it; a colonist incapable of violence cannot."""
    for name in names:
        cell = live.colonists()[name]["position"]
        knife_x, knife_z = cell["x"] + 1, cell["z"]
        run_game.require_success(live.call_tool(SPAWN_THING_TOOL, {"defName": "MeleeWeapon_Knife", "x": knife_x, "z": knife_z}), "spawning a knife")
        if right_click_equip(live, name, knife_x, knife_z):
            return name
    raise SystemExit("STOPPED: no colonist could take a right-click Equip order")


def expect_dropped(record, decisions, colonist, cause, what_happened):
    result = decisions.get(colonist, {}).get("result", "no decision arrived")
    record.expect(f"a reply for a colonist who {what_happened} is dropped", result.startswith("dropped:") and cause in result, f"{colonist}: {result}")


def check_stale_replies(live, record):
    """Milestone 1.2: a reply is dropped when its colonist went down, broke, died, or got a player order while the model was answering."""
    live.new_colony()
    live.set_minds(True)
    names = colonists_with_calls_in_flight(live)
    record.expect("every colonist waits for the model", live.fake.colonists_waiting() >= set(names), f"waiting: {sorted(live.fake.colonists_waiting())}")
    downed, broken, drafted = names[:3]
    live.debug_action(DAMAGE_UNTIL_DOWN, downed)
    live.debug_action(SAD_WANDER, broken)
    run_game.require_success(live.call_tool(SET_DRAFT_TOOL, {"pawnName": drafted, "drafted": True}), f"drafting {drafted}")
    decisions = live.wait_for_decisions(names[:3])
    expect_dropped(record, decisions, downed, "went down", "went down")
    expect_dropped(record, decisions, broken, "mental break", "had a mental break")
    expect_dropped(record, decisions, drafted, "player drafted", "was drafted by the player")

    live.new_colony()
    names = colonists_with_calls_in_flight(live)
    killed, *others = names[:3]
    live.debug_action(DAMAGE_TO_DEATH, killed)
    ordered = give_an_equip_order_to_one_of(live, others)
    left_alone = next(name for name in others if name != ordered)
    decisions = live.wait_for_decisions([killed, ordered, left_alone])
    expect_dropped(record, decisions, killed, "died", "died")
    expect_dropped(record, decisions, ordered, "player gave", "got a player order")
    kept = decisions.get(left_alone, {}).get("result", "no decision arrived")
    record.expect("a reply for a colonist nothing happened to is carried out", kept.startswith("Done"), f"{left_alone}: {kept}")


CELLS_TO_THE_FAR_KNIFE = 50
CHUNK_MS_WHILE_THE_ORDER_RUNS = 5000


def far_cell_the_colonist_can_reach(live, name):
    cell = live.colonists()[name]["position"]
    arguments = {"x": cell["x"] + CELLS_TO_THE_FAR_KNIFE, "z": cell["z"], "maxSearchRadius": 30, "reachablePawnName": name, "requireStandable": True, "requireNotFogged": True}
    found = live.call_tool(FIND_CELL_NEAR_TOOL, arguments).get("cell")
    if not found:
        raise SystemExit(f"STOPPED: no reachable cell about {CELLS_TO_THE_FAR_KNIFE} cells from {name}")
    return found["x"], found["z"]


def right_click_equip(live, name, x, z):
    """Order the colonist the way a player does: select them, right-click the knife, choose Equip. Return the menu label, or None when the option is off."""
    run_game.require_success(live.call_tool(SELECT_PAWN_TOOL, {"pawnName": name}), f"selecting {name}")
    menu = live.call_tool(RIGHT_CLICK_TOOL, {"x": x, "z": z})
    option = next((option for option in menu.get("options", []) if option["label"].startswith("Equip") and not option["disabled"]), None)
    if option is None:
        live.call_tool(CLOSE_MENU_TOOL, {})
        return None
    run_game.require_success(live.call_tool(EXECUTE_MENU_OPTION_TOOL, {"optionIndex": option["index"]}), f"choosing {option['label']} for {name}")
    return option["label"]


def order_line_in(prompt, cell_text):
    return next((line.strip() for line in prompt.splitlines() if cell_text in line and "equipping" in line), None)


def check_player_orders(live, record):
    """Milestone 1.3: a right-click order runs to its end while the colonist's mind waits, and the colonist's next prompt names it."""
    live.new_colony()
    names = sorted(live.colonists())
    for name in names:
        listener = next(other for other in names if other != name)
        live.fake.answer_colonist_with(name, "say", {"to": listener, "text": "I am here.", "thought": "I talk to keep the others close."})
    live.set_minds(True)
    live.play_until(lambda: {decision.get("colonist") for decision in decisions_without_errors(live.decisions)} >= set(names), most_chunks=4)

    knife_x, knife_z = 0, 0
    ordered, label = None, None
    for name in names:
        knife_x, knife_z = far_cell_the_colonist_can_reach(live, name)
        run_game.require_success(live.call_tool(SPAWN_THING_TOOL, {"defName": "MeleeWeapon_Knife", "x": knife_x, "z": knife_z}), "spawning a far knife")
        requests_before = len(live.fake.prompts)
        label = right_click_equip(live, name, knife_x, knife_z)
        if label:
            ordered = name
            break
    if ordered is None:
        raise SystemExit("STOPPED: no colonist could take a right-click Equip order")
    position = live.colonists()[ordered]["position"]
    run_game.require_success(live.call_tool(SPAWN_THING_TOOL, {"defName": "MeleeWeapon_Club", "x": position["x"], "z": position["z"] + 1}), "spawning a club")
    live.fake.answer_colonist_with(ordered, "equip", {"label": "club", "thought": "A club suits me better."})
    record.expect("a player right-clicks an order", True, f"{ordered}: {label} at ({knife_x},{knife_z})")

    ended_line = lambda: next((line for line in live.mod_log_lines() if line.startswith(f"[ColonyAgents] {ordered}'s order from the player ended")), None)
    live.play_until(lambda: ended_line() is not None, most_chunks=16, chunk_ms=CHUNK_MS_WHILE_THE_ORDER_RUNS)
    lines = live.mod_log_lines()
    waited = next((line for line in lines if line.startswith(f"[ColonyAgents] {ordered}'s mind waits until the player's order ends")), None)
    record.expect("the mind was due while the order ran, and waited", waited, waited or "no wait line in the mod log")
    ended = ended_line() or "the order did not end"
    record.expect("the order runs to its end", ended.endswith(": finished"), ended)

    live.play_until(lambda: live.fake.prompts_from(ordered, requests_before), most_chunks=4)
    prompts = live.fake.prompts_from(ordered, requests_before)
    cell_text = f"at ({knife_x},{knife_z})"
    first = order_line_in(prompts[0], cell_text) if prompts else None
    record.expect("the next prompt names the order and how it ended", first and first.endswith(": finished"), first or f"{len(prompts)} prompts after the order, none names it")
    asked_while_running = [prompt for prompt in prompts if not (order_line_in(prompt, cell_text) or "").endswith(": finished")]
    record.expect("the model was not asked while the order ran", prompts and not asked_while_running, f"{len(asked_while_running)} of {len(prompts)} prompts came before the order ended")

    live.play_until(lambda: any(decision.get("colonist") == ordered and decision.get("action", "").startswith("equip") for decision in live.decisions), most_chunks=3)
    after = next((decision for decision in live.decisions if decision.get("colonist") == ordered and decision.get("action", "").startswith("equip")), {})
    record.expect("the mind chooses again once the order ended", after.get("result", "").startswith("Done"), f"{after.get('action', 'no equip decision')} -> {after.get('result', '')}")


def check_minds_leave(live, record):
    """Milestone 1.4: when a colonist dies their mind is removed, the next save has no mind for them, and the others keep theirs."""
    before_save, after_save = "verify-minds-leave-before", "verify-minds-leave-after"
    live.new_colony()
    live.set_minds(True)
    pawn_ids = {name: colonist["thingIdNumber"] for name, colonist in live.colonists().items()}
    names = sorted(pawn_ids)
    live.play_until(lambda: {decision.get("colonist") for decision in decisions_without_errors(live.decisions)} >= set(names), most_chunks=4)
    live.save(before_save)
    saved = live.minds_saved_in(before_save)
    record.expect("the save holds a mind for every colonist", saved >= set(pawn_ids.values()), f"minds saved for pawns {sorted(saved)}, colonists {pawn_ids}")

    dead, *living = names
    live.debug_action(DAMAGE_TO_DEATH, dead)
    live.play(chunk_ms=3000)
    gone = next((line for line in live.mod_log_lines() if f"(pawn {pawn_ids[dead]}) is gone" in line), None)
    record.expect("the mind is removed when its colonist dies", gone and gone.endswith("they died"), gone or "no line in the mod log")
    live.save(after_save)
    saved = live.minds_saved_in(after_save)
    record.expect("the next save has no mind for the dead colonist", pawn_ids[dead] not in saved, f"{dead} is pawn {pawn_ids[dead]}; minds saved for pawns {sorted(saved)}")
    kept = {pawn_ids[name] for name in living}
    record.expect("the living colonists keep their minds", saved >= kept, f"living pawns {sorted(kept)}; minds saved for pawns {sorted(saved)}")


def check_mind_panel(live, record):
    """Milestone 1.5: the Mind tab shows every logged decision of the colonist, their last thought, their plan note, and what they heard."""
    live.new_colony()
    watched, speaker, *_ = sorted(live.colonists())
    heard = "The berries by the river look ripe."
    plan = "gather berries, then build a bed"
    live.fake.answer_colonist_with(speaker, "say", {"to": watched, "text": heard, "thought": "I tell the others where food is."})
    live.fake.answer_colonist_with(watched, "say", {"to": speaker, "text": "I will look.", "thought": "Food first.", "plan": plan})
    live.set_minds(True)
    live.play_until(lambda: len([decision for decision in live.decisions if decision.get("colonist") == watched]) >= 3, most_chunks=6)

    run_game.require_success(live.call_tool(SELECT_PAWN_TOOL, {"pawnName": watched}), f"selecting {watched}")
    run_game.require_success(live.call_tool(OPEN_INSPECT_TAB_TOOL, {"inspectTabId": MIND_TAB_ID}), "opening the Mind tab")
    labels = mind_tab_labels(live.call_tool(UI_LAYOUT_TOOL, {"includeOffscreen": True}))
    live.read_new_decisions()
    logged = [decision for decision in live.decisions if decision.get("colonist") == watched]
    rows = mind_tab_rows(labels)
    missing = decisions_missing_from_mind_tab(logged, rows)
    record.expect("the colonist has decisions in minds.jsonl", len(logged) >= 3, f"{len(logged)} decisions logged for {watched}")
    record.expect(
        "every logged decision appears in the Mind tab",
        logged and not missing,
        f"{len(rows)} rows in the tab, {len(logged)} logged, {len(missing)} missing" + (f", first missing: {missing[0].get('action')} -> {missing[0].get('result')}" if missing else ""),
    )
    record.expect("the tab shows the last thought", "Food first." in labels, "labels: " + " | ".join(labels[:6]))
    record.expect("the tab shows the plan note", plan in labels, "labels: " + " | ".join(labels[:6]))
    record.expect("the tab shows what the colonist heard", f"{speaker}: {heard}" in labels, "labels: " + " | ".join(labels[:8]))


def place_near(live, designator, cell, width=1, height=1, stuff=None):
    """Place a designator on the first spot east of a cell where the game accepts every cell, and return those cells."""
    arguments, cells = scenarios.spot_near(live.call_tool, designator, cell, width, height, stuff)
    run_game.require_success(live.call_tool(APPLY_DESIGNATOR_TOOL, arguments), f"placing {designator}")
    return cells


def turn_off_work(live, colonists, work_types):
    """Set each work type to 0 for every colonist who is capable of it; a colonist incapable of it never does it anyway."""
    for name in colonists:
        incapable = set(live.call_tool(PAWN_STATUS_TOOL, {"pawn": name})["pawns"][0].get("incapableWork", []))
        for work_type in set(work_types) - incapable:
            run_game.require_success(live.call_tool(SET_WORK_PRIORITY_TOOL, {"pawn": name, "workType": work_type, "priority": 0}), f"turning {work_type} off for {name}")


def growing_strip_near(live, cell, width):
    """Place a growing zone of cells in a row at the first spot near a cell, row by row outward and each row east then west, where the game takes all of them, and return its cells."""
    for rows_north in ROWS_SEARCHED_FOR_A_GROWING_STRIP:
        for cells_east in CELLS_SEARCHED_ALONG_A_ROW:
            arguments = {"designatorId": GROWING_ZONE_DESIGNATOR, "x": cell["x"] + cells_east, "z": cell["z"] + rows_north, "width": width, "height": 1, "keepSelected": False}
            if live.call_tool(APPLY_DESIGNATOR_TOOL, {**arguments, "dryRun": True}).get("acceptedCellCount") == width:
                run_game.require_success(live.call_tool(APPLY_DESIGNATOR_TOOL, arguments), "placing a growing zone")
                return [(arguments["x"] + east, arguments["z"]) for east in range(width)]
    raise SystemExit(f"STOPPED: no spot {max(ROWS_SEARCHED_FOR_A_GROWING_STRIP)} rows or fewer from ({cell['x']},{cell['z']}) takes a growing zone of {width} cells")


def check_colony_needs(live, record):
    """Milestone 2.1: a colonist's prompt shows their own work priorities and schedule, days of food, beds against colonists, and ripe crops. The map's animals go first, so none grazes the ripe rice, and each rice cell is cleared of its wild plants, so the rice is the only plant there, as it would be once sown."""
    live.new_colony()
    for path in DESTROY_ANIMALS_THAT_GRAZE:
        run_game.require_success(live.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": path}), path)
    colonists = live.colonists()
    watched = sorted(colonists)[0]
    cell = colonists[watched]["position"]
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": True}), "turning god mode on")
    place_near(live, BED_DESIGNATOR, cell, stuff="WoodLog")
    ripe = 3
    rice = growing_strip_near(live, cell, ripe)
    for x, z in rice:
        run_game.require_success(live.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": DESTROY_THINGS_ON_A_CELL, "x": x, "z": z}), f"clearing the wild plants from ({x},{z})")
        run_game.require_success(live.call_tool(SPAWN_THING_TOOL, {"defName": "Plant_Rice", "x": x, "z": z}), "planting rice")
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": False}), "turning god mode off")
    live.set_minds(True)
    run_game.require_success(live.call_tool(STEP_TICKS_TOOL, {"ticks": TICKS_UNTIL_MINDS_SEED_PRIORITIES}), "letting the minds seed work priorities")
    turn_off_work(live, colonists, PLANT_WORK)
    for x, z in rice:
        run_game.require_success(live.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": GROW_TO_MATURITY, "x": x, "z": z}), "growing rice to maturity")
    since = len(live.fake.prompts)
    crops = latest_line_once(live, watched, "Crops ready to harvest:", since, lambda line: "Rice plant" in line)
    prompts = live.fake.prompts_from(watched, since_request=since)
    record.expect("the colonist asked the model", bool(prompts), f"{len(prompts)} prompts from {watched}")
    prompt = prompts[-1] if prompts else ""
    shown = work_priorities_in_prompt(prompt)
    held = work_priorities_in_status(live.call_tool(PAWN_STATUS_TOOL, {"pawn": watched}))
    differing = {work_type: (shown.get(work_type), held[work_type]) for work_type in held if shown.get(work_type) != held[work_type]}
    record.expect("the prompt shows the colonist's own work priorities as the game holds them", shown and not differing, f"{len(shown)} work types shown; differing (prompt, game): {differing}")
    schedule = prompt_line(prompt, "My schedule:") or ""
    record.expect("the prompt shows the colonist's schedule", "sleep 22-5" in schedule and "anything 6-21" in schedule, schedule or "no schedule line")
    count = len(colonists)
    food = prompt_line(prompt, "Food:") or ""
    record.expect("the prompt gives days of food for every colonist", f"for {count} colonists" in food and "left" in food, food or "no food line")
    beds = prompt_line(prompt, "Beds:") or ""
    record.expect("the prompt counts beds against colonists, and the bed outdoors as outside a roofed bedroom", beds == f"Beds: 1 for {count} colonists, 0 in a roofed bedroom", beds or "no beds line")
    record.expect("the prompt counts the ripe crops", f"Rice plant x{ripe}" in crops, crops)


def latest_line_once(live, colonist, start, since, shows):
    """Play until the colonist's newest prompt since a request has a line starting with this text that shows what is wanted, and return that line."""

    def newest_line():
        later = live.fake.prompts_from(colonist, since_request=since)
        return (prompt_line(later[-1], start) or f"no {start} line") if later else "no prompt"

    live.play_until(lambda: shows(newest_line()), most_chunks=4)
    return newest_line()


def cooks_held(live, colonists):
    """The colonists who have Cooking work, as the game holds their priorities, written the way the Cooking line names them."""
    held = {name: work_priorities_in_status(live.call_tool(PAWN_STATUS_TOOL, {"pawn": name})).get("Cooking") for name in colonists}
    cooks = sorted(((priority, name) for name, priority in held.items() if isinstance(priority, int) and priority > 0))
    return ", ".join(f"{name} {priority}" for priority, name in cooks)


def check_settling_needs(live, record):
    """The colony needs count the beds in a roofed bedroom and say where the colony can cook: no campfire or stove, then a campfire with no meal bill, then its meal bill, each with the colonists who have Cooking work as the game holds them."""
    live.new_colony()
    colonists = live.colonists()
    watched = sorted(colonists)[0]
    cell = colonists[watched]["position"]
    corner, _, _ = scenarios.spawn_hut(live.call_tool, colonists)
    inside_the_hut = {(corner[0] + east, corner[1] + north) for east in range(1, scenarios.HUT_SIDE - 1) for north in range(1, scenarios.HUT_SIDE - 1)}
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": True}), "turning god mode on")
    place_near(live, BED_DESIGNATOR, {"x": cell["x"], "z": cell["z"] + 3}, stuff="WoodLog")
    bed_in_the_hut = place_near(live, BED_DESIGNATOR, {"x": corner[0] - 1, "z": corner[1] + 2}, stuff="WoodLog")
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": False}), "turning god mode off")
    if not set(bed_in_the_hut) <= inside_the_hut:
        raise SystemExit(f"STOPPED: the second bed went to {bed_in_the_hut}, outside the hut's cells {sorted(inside_the_hut)}")
    live.set_minds(True)
    run_game.require_success(live.call_tool(STEP_TICKS_TOOL, {"ticks": TICKS_UNTIL_MINDS_SEED_PRIORITIES}), "letting the minds seed work priorities")
    count = len(colonists)
    cooks = cooks_held(live, colonists)
    cooking_work = f"Cooking work: {cooks}" if cooks else "nobody has Cooking work"

    since = len(live.fake.prompts)
    beds = latest_line_once(live, watched, "Beds:", since, lambda line: line.startswith("Beds:"))
    record.expect("with the hut open to the sky, the beds line counts both beds and none in a roofed bedroom", beds == f"Beds: 2 for {count} colonists, 0 in a roofed bedroom", beds)
    cooking = latest_line_once(live, watched, "Cooking:", since, lambda line: line.startswith("Cooking:"))
    record.expect("with nothing to cook on, the cooking line says so and names the colonists with Cooking work", cooking == f"Cooking: no campfire or stove yet; {cooking_work}", cooking)

    roof_over(live, (corner[0] + 1, corner[1] + 1), (corner[0] + scenarios.HUT_SIDE - 2, corner[1] + scenarios.HUT_SIDE - 2))
    since = len(live.fake.prompts)
    beds = latest_line_once(live, watched, "Beds:", since, lambda line: "1 in a roofed bedroom" in line)
    record.expect("once the hut has a roof, the beds line counts its bed in a roofed bedroom", beds == f"Beds: 2 for {count} colonists, 1 in a roofed bedroom", beds)

    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": True}), "turning god mode on")
    place_near(live, CAMPFIRE_DESIGNATOR, {"x": cell["x"], "z": cell["z"] - 3})
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": False}), "turning god mode off")
    since = len(live.fake.prompts)
    cooking = latest_line_once(live, watched, "Cooking:", since, lambda line: "Campfire" in line)
    record.expect("with a campfire and no bill, the cooking line names the campfire and the missing meal bill", cooking == f"Cooking: Campfire, no meal bill yet; {cooking_work}", cooking)

    meals = {"recipe": "cook simple meal", "bench": "campfire", "keep": 10}
    result = result_of_mind_action(live, watched, "add_bill", meals, bill_line(meals))
    record.expect("the colonist's meal bill at the campfire is added", result.startswith("Done") and "cook simple meal" in result, f"{watched}: {result}")
    since = len(live.fake.prompts)
    cooking = latest_line_once(live, watched, "Cooking:", since, lambda line: "meal bill at" in line)
    record.expect("the next cooking line counts the meal bill at the campfire", cooking == f"Cooking: 1 meal bill at Campfire; {cooking_work}", cooking)


def colonist_with_work_they_cannot_do(live):
    """A colonist with at least one work type they are incapable of, with their work priorities as the game holds them."""
    for name in sorted(live.colonists()):
        held = work_priorities_in_status(live.call_tool(PAWN_STATUS_TOOL, {"pawn": name}))
        if "cannot" in held.values():
            return name, held
    raise SystemExit("STOPPED: no colonist in this colony is incapable of any work type")


def newest_decision_starting(live, colonist, action_start):
    return next((decision for decision in reversed(live.decisions) if decision.get("colonist") == colonist and decision.get("action", "").startswith(action_start)), None)


def check_set_work_priority(live, record):
    """Milestone 2.2: a colonist sets their own priority for a work type, and a refusal for work they are incapable of names the cause."""
    live.new_colony()
    live.set_minds(True)
    run_game.require_success(live.call_tool(STEP_TICKS_TOOL, {"ticks": TICKS_UNTIL_MINDS_SEED_PRIORITIES}), "letting the minds seed work priorities")
    watched, held = colonist_with_work_they_cannot_do(live)
    taken_up = next(work_type for work_type, priority in sorted(held.items()) if priority not in ("cannot", 1))
    incapable = next(work_type for work_type, priority in sorted(held.items()) if priority == "cannot")

    live.fake.answer_colonist_with(watched, "set_work_priority", {"work": taken_up, "priority": 1, "thought": f"I will put {taken_up} first."})
    live.play_until(lambda: newest_decision_starting(live, watched, "set_work_priority " + taken_up), most_chunks=4)
    decision = newest_decision_starting(live, watched, "set_work_priority " + taken_up) or {}
    result = decision.get("result", "no decision arrived")
    record.expect("the colonist's set_work_priority is carried out", result.startswith("Done") and taken_up in result, f"{watched}: {result}")
    now_held = work_priorities_in_status(live.call_tool(PAWN_STATUS_TOOL, {"pawn": watched}))
    record.expect("the game holds the new priority", now_held.get(taken_up) == 1, f"{taken_up}: {held.get(taken_up)} before, {now_held.get(taken_up)} now")

    asked_before = len(live.fake.prompts)
    live.fake.answer_colonist_with(watched, "set_work_priority", {"work": incapable, "priority": 1, "thought": f"I will try {incapable}."})
    live.play_until(lambda: newest_decision_starting(live, watched, "set_work_priority " + incapable), most_chunks=4)
    decision = newest_decision_starting(live, watched, "set_work_priority " + incapable) or {}
    result = decision.get("result", "no decision arrived")
    record.expect("work the colonist is incapable of is refused, naming the cause", result.startswith("Refused") and "incapable" in result and incapable in result, f"{watched}: {result}")
    refused_held = work_priorities_in_status(live.call_tool(PAWN_STATUS_TOOL, {"pawn": watched}))
    record.expect("the refused work stays as it was", refused_held.get(incapable) == "cannot", f"{incapable}: {refused_held.get(incapable)}")

    live.fake.answer_colonist_with(watched, "keep_going", {"thought": "Fine."})
    live.play_until(lambda: live.fake.prompts_from(watched, since_request=asked_before + 1), most_chunks=4)
    later = live.fake.prompts_from(watched, since_request=asked_before + 1)
    prompt = later[-1] if later else ""
    shown = work_priorities_in_prompt(prompt)
    record.expect("the next prompt shows the new priority", shown.get(taken_up) == 1, f"{taken_up} shown as {shown.get(taken_up)}")
    record.expect("the next prompt tells the colonist why the refused change did not work", "incapable" in prompt, prompt_line(prompt, "set_work_priority " + incapable) or "no line naming the refusal")


def prompt_lines_once(live, colonist, since, line_of, wanted, most_chunks):
    """Play until a prompt from the colonist since a request has a line that holds what is wanted, and return every such line."""

    def lines():
        return [line for line in (line_of(prompt) or "" for prompt in live.fake.prompts_from(colonist, since_request=since)) if wanted in line]

    live.play_until(lambda: bool(lines()), most_chunks=most_chunks)
    return lines()


def check_idle_colonist(live, record):
    """A colonist with every work type off wanders idly, and both their own prompt and another colonist's prompt call them idle."""
    live.new_colony()
    watched, other = sorted(live.colonists())[:2]
    live.set_minds(True)
    run_game.require_success(live.call_tool(STEP_TICKS_TOOL, {"ticks": TICKS_UNTIL_MINDS_SEED_PRIORITIES}), "letting the minds seed work priorities")
    held = work_priorities_in_status(live.call_tool(PAWN_STATUS_TOOL, {"pawn": watched}))
    turn_off_work(live, [watched], [work_type for work_type, priority in held.items() if priority != "cannot"])
    asked_before = len(live.fake.prompts)

    own = prompt_lines_once(live, watched, asked_before, lambda prompt: prompt_line(prompt, "You are now:"), "You are now: wandering", MOST_CHUNKS_UNTIL_IDLE)
    record.expect("a colonist with every work type off wanders, and their prompt calls them idle", bool(own) and all("(idle)" in line for line in own), "; ".join(own) or f"{watched} never wandered")

    seen = prompt_lines_once(live, other, asked_before, lambda prompt: prompt_line(prompt, f"{watched} at ("), "now: wandering", MOST_CHUNKS_UNTIL_IDLE)
    record.expect("another colonist's prompt calls them idle too", bool(seen) and all("now: wandering (idle)" in line for line in seen), "; ".join(seen)[:600] or f"{other} never saw {watched} wander")


def check_set_schedule(live, record):
    """Milestone 2.3: a colonist sets their own schedule, and a change that leaves too little sleep is refused with the sleep hours left."""
    live.new_colony()
    watched = sorted(live.colonists())[0]
    live.fake.answer_colonist_with(watched, "set_schedule", {"from_hour": 18, "to_hour": 21, "kind": "recreation", "thought": "I need time to unwind."})
    live.set_minds(True)
    live.play_until(lambda: newest_decision_starting(live, watched, "set_schedule 18 21"), most_chunks=4)
    decision = newest_decision_starting(live, watched, "set_schedule 18 21") or {}
    result = decision.get("result", "no decision arrived")
    record.expect("the colonist's set_schedule is carried out", result.startswith("Done") and "recreation 18-21" in result, f"{watched}: {result}")

    asked_before = len(live.fake.prompts)
    live.fake.answer_colonist_with(watched, "set_schedule", {"from_hour": 0, "to_hour": 23, "kind": "work", "thought": "I will work all day."})
    live.play_until(lambda: newest_decision_starting(live, watched, "set_schedule 0 23"), most_chunks=4)
    decision = newest_decision_starting(live, watched, "set_schedule 0 23") or {}
    result = decision.get("result", "no decision arrived")
    record.expect("a day with too little sleep is refused, naming the sleep hours left", result.startswith("Refused") and "0 sleep hours" in result, f"{watched}: {result}")

    live.fake.answer_colonist_with(watched, "keep_going", {"thought": "Fine."})
    live.play_until(lambda: live.fake.prompts_from(watched, since_request=asked_before + 1), most_chunks=4)
    later = live.fake.prompts_from(watched, since_request=asked_before + 1)
    prompt = later[-1] if later else ""
    schedule = prompt_line(prompt, "My schedule:") or ""
    record.expect("the next prompt shows the schedule the game holds, with the recreation hours and the night kept", "recreation 18-21" in schedule and "sleep 22-5" in schedule, schedule or "no schedule line")


def prompt_section(prompt, heading):
    """A heading line of the prompt and the indented lines under it, or no lines when the prompt lacks the heading."""
    lines = prompt.splitlines()
    if heading not in lines:
        return []
    start = lines.index(heading)
    end = next((index for index in range(start + 1, len(lines)) if not lines[index].startswith(" ")), len(lines))
    return lines[start:end]


def colony_section(prompt):
    return prompt_section(prompt, COLONY_VIEW_HEADING)


def count_of_kind(lines, label):
    """How many of one kind the colony section lists: the xN after the label, or 1 when it shows a single one."""
    line = next((line for line in lines if line.strip().startswith(label)), None)
    if line is None:
        return 0
    counted = re.match(re.escape(label) + r" x(\d+)", line.strip())
    return int(counted.group(1)) if counted else 1


def check_colony_view(live, record):
    """Milestone 3.1: a colonist's prompt shows the colony: stock, zones, buildings, blueprints and bills, nearest first and capped."""
    live.new_colony()
    colonists = live.colonists()
    watched = sorted(colonists)[0]
    cell = colonists[watched]["position"]
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": True}), "turning god mode on")
    stove_x, stove_z = place_near(live, STOVE_DESIGNATOR, cell)[0]
    run_game.require_success(live.call_tool(ADD_BILL_TOOL, {"x": stove_x, "z": stove_z, "recipe": "CookMealSimple", "repeatMode": "count", "count": 5}), "adding a meal bill")
    place_near(live, STOCKPILE_DESIGNATOR, {"x": cell["x"], "z": cell["z"] + 3}, width=3, height=2)
    place_near(live, GROWING_ZONE_DESIGNATOR, {"x": cell["x"], "z": cell["z"] + 6}, width=3)
    gold = 500
    run_game.require_success(live.call_tool(SPAWN_THING_TOOL, {"defName": "Gold", "stackCount": gold, "x": cell["x"], "z": cell["z"] - 1}), "spawning gold")
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": False}), "turning god mode off")
    walls = len(place_near(live, WALL_DESIGNATOR, {"x": cell["x"], "z": cell["z"] - 4}, width=4, stuff="WoodLog"))
    zones = live.call_tool(LIST_ZONES_TOOL, {}).get("zones", [])
    live.set_minds(True)
    run_game.require_success(live.call_tool(STEP_TICKS_TOOL, {"ticks": TICKS_UNTIL_MINDS_SEED_PRIORITIES}), "letting the minds seed work priorities")
    turn_off_work(live, colonists, WORK_THAT_CHANGES_THE_COLONY)
    asked_before = len(live.fake.prompts)
    live.play_until(lambda: live.fake.prompts_from(watched, since_request=asked_before), most_chunks=4)
    prompts = live.fake.prompts_from(watched, since_request=asked_before)
    record.expect("the colonist asked the model", bool(prompts), f"{len(prompts)} prompts from {watched}")
    section = colony_section(prompts[-1] if prompts else "")
    record.expect("the prompt has a colony section", bool(section), f"{len(section)} lines")
    stock = next((line for line in section if line.strip().startswith("Stock:")), "")
    record.expect("the stock shows what the colony holds", f"Gold x{gold}" in stock, stock or "no stock line")
    for zone in zones:
        label, cells = zone.get("label", "?"), zone.get("cellCount", "?")
        shown = next((line.strip() for line in section if line.strip().startswith(label + ":")), "")
        record.expect(f"the zones show {label} with its size", f"{cells} cells" in shown, shown or f"no line for {label}")
    record.expect("the colony section lists the zones placed", len(zones) == 2, f"{len(zones)} zones in the game")
    stove = next((line.strip() for line in section if line.strip().startswith("Fueled stove")), "")
    record.expect("the buildings show the stove where it stands", f"({stove_x},{stove_z})" in stove, stove or "no stove line")
    planned = count_of_kind(section, "Wall blueprint") + count_of_kind(section, "Wall frame")
    record.expect("the blueprints and frames count the walls placed", planned == walls, f"{planned} walls shown, {walls} placed")
    bill = next((line.strip() for line in section if "Cook simple meal" in line), "")
    record.expect("the bills show the meal bill at its bench with the meals left", "Fueled stove" in bill and "5" in bill.split(")")[-1], bill or "no bill line")
    characters = len("\n".join(section))
    record.expect("the colony section stays small", characters <= COLONY_VIEW_MOST_CHARACTERS, f"{characters} characters")


def first_decision_since(live, colonist, action, since):
    return next((decision for decision in live.decisions[since:] if decision.get("colonist") == colonist and decision.get("action") == action), None)


def zone_arguments(kind, cells):
    xs, zs = [x for x, _ in cells], [z for _, z in cells]
    return {"kind": kind, "x": min(xs), "z": min(zs), "x2": max(xs), "z2": max(zs)}


def zone_line(arguments):
    return f"place_zone {arguments['kind']} {arguments['x']} {arguments['z']} {arguments['x2']} {arguments['z2']}"


def result_of_mind_action(live, colonist, tool, arguments, line):
    """Have the fake model answer one tool call, play until the mind carries out the action with this line, and return its result."""
    since = len(live.decisions)
    live.fake.answer_colonist_with(colonist, tool, {**arguments, "thought": "The colony needs this."})
    live.play_until(lambda: first_decision_since(live, colonist, line, since), most_chunks=4)
    return (first_decision_since(live, colonist, line, since) or {}).get("result", "no decision arrived")


def place_zone_by_mind(live, colonist, arguments):
    return result_of_mind_action(live, colonist, "place_zone", arguments, zone_line(arguments))


def zone_held(live, result):
    made = MADE_ZONE.search(result)
    label = made.group(1) if made else ""
    return label, next((zone for zone in live.call_tool(LIST_ZONES_TOOL, {}).get("zones", []) if zone.get("label") == label), None)


def check_place_zone(live, record):
    """Milestone 3.2: a colonist places stockpile and growing zones; taken cells, poor soil and too many cells are refused with the cause."""
    live.new_colony()
    colonists = live.colonists()
    watched = sorted(colonists)[0]
    cell = colonists[watched]["position"]
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": True}), "turning god mode on")
    floor = place_near(live, FLOOR_DESIGNATOR, {"x": cell["x"], "z": cell["z"] - 6}, width=2, height=2)
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": False}), "turning god mode off")
    _, store = scenarios.spot_near(live.call_tool, STOCKPILE_DESIGNATOR, {"x": cell["x"], "z": cell["z"] - 2}, width=3)
    live.set_minds(True)
    live.play_until(lambda: live.fake.prompts_from(watched), most_chunks=4)
    first = live.fake.prompts_from(watched)
    soil = SOIL_PATCH.search(first[-1] if first else "")
    record.expect("the prompt names a patch of fertile soil", soil is not None, soil.group(0) if soil else (prompt_line(first[-1], "Fertile soil:") if first else None) or "no soil line")
    if soil is None:
        return
    patch = {"kind": "growing", "x": int(soil.group(1)), "z": int(soil.group(2)), "x2": int(soil.group(3)), "z2": int(soil.group(4))}

    result = place_zone_by_mind(live, watched, zone_arguments("stockpile", store))
    label, held = zone_held(live, result)
    record.expect("the colonist's stockpile zone is made", result.startswith("Done") and "3 cells" in result, f"{watched}: {result}")
    record.expect("the game holds the stockpile zone", held is not None and held.get("cellCount") == 3, f"{label}: {held}")

    result = place_zone_by_mind(live, watched, patch)
    label, held = zone_held(live, result)
    record.expect("a growing zone on the fertile soil the prompt named is made", result.startswith("Done") and held is not None, f"{watched}: {result}")
    record.expect("the growing zone takes most of the patch", held is not None and held.get("cellCount", 0) >= FEWEST_CELLS_A_SOIL_PATCH_FARMS, f"{label}: {held}")

    result = place_zone_by_mind(live, watched, patch)
    record.expect("the same zone again is refused, naming the cells already in a zone", result.startswith("Refused") and "already in a zone" in result, f"{watched}: {result}")

    result = place_zone_by_mind(live, watched, zone_arguments("growing", floor))
    record.expect("a growing zone on a concrete floor is refused for poor soil", result.startswith("Refused") and "soil too poor to grow in: 4" in result, f"{watched}: {result}")

    too_big = {"kind": "stockpile", "x": cell["x"], "z": cell["z"], "x2": cell["x"] + 12, "z2": cell["z"] + 11}
    result = place_zone_by_mind(live, watched, too_big)
    record.expect("a zone over more than 144 cells is refused, naming the cap", result.startswith("Refused") and "144" in result and "156" in result, f"{watched}: {result}")

    asked_before = len(live.fake.prompts)
    live.fake.answer_colonist_with(watched, "keep_going", {"thought": "Done zoning."})
    live.play_until(lambda: live.fake.prompts_from(watched, since_request=asked_before), most_chunks=4)
    later = live.fake.prompts_from(watched, since_request=asked_before)
    section = colony_section(later[-1] if later else "")
    zones = [zone.get("label", "?") for zone in live.call_tool(LIST_ZONES_TOOL, {}).get("zones", [])]
    missing = [zone for zone in zones if not any(line.strip().startswith(zone + ":") for line in section)]
    record.expect("the next prompt lists the zones the colonist made", len(zones) == 2 and not missing, f"zones in the game: {zones}; missing from the prompt: {missing}")


def planned_builds(cells_info):
    """The blueprints and frames in a get_cells_info answer: the building each will become, by cell."""
    page = cells_info.get("page", {})
    if page.get("returned") != page.get("total"):
        raise SystemExit(f"STOPPED: the cells answer came in pages: {page}")
    return {
        (cell["x"], cell["z"]): thing["defName"].split("_", 1)[1]
        for cell in cells_info.get("cells", [])
        for thing in cell.get("things", [])
        if thing.get("defName", "").startswith(PLANNED_PREFIXES)
    }


def planned_in(live, x, z, width=1, height=1):
    return planned_builds(live.call_tool(CELLS_INFO_TOOL, {"x": x, "z": z, "width": width, "height": height}))


def build_line(arguments):
    return f"build {arguments['what']} {arguments['x']} {arguments['z']}"


def check_build(live, record):
    """Milestone 3.3: a colonist places a building and a closed room as blueprints; a wall that closes off a door and an unknown building are refused with the cause, a cell another blueprint holds is refused with the nearest cell where the building fits, and room walls on a bed are refused with a bigger room that takes the bed in."""
    live.new_colony()
    colonists = live.colonists()
    watched = sorted(colonists)[0]
    cell = colonists[watched]["position"]
    bed_spot, _ = scenarios.spot_near(live.call_tool, BED_DESIGNATOR, {"x": cell["x"], "z": cell["z"] + 4}, stuff="WoodLog")
    _, room_spot = scenarios.spot_near(live.call_tool, WALL_DESIGNATOR, {"x": cell["x"], "z": cell["z"] - 3}, width=5, height=6, stuff="WoodLog")
    corner_x, south_of_room = min(x for x, _ in room_spot), min(z for _, z in room_spot)
    room = {"x": corner_x, "z": south_of_room + 1, "width": 3, "depth": 3}
    live.set_minds(True)
    run_game.require_success(live.call_tool(STEP_TICKS_TOOL, {"ticks": TICKS_UNTIL_MINDS_SEED_PRIORITIES}), "letting the minds seed work priorities")
    turn_off_work(live, colonists, WORK_THAT_TOUCHES_BLUEPRINTS)

    bed = {"what": "bed", "x": bed_spot["x"], "z": bed_spot["z"]}
    result = result_of_mind_action(live, watched, "build", bed, build_line(bed))
    record.expect("the colonist's build of a bed is carried out", result.startswith("Done") and "placed a blueprint for a bed" in result, f"{watched}: {result}")
    held = planned_in(live, bed["x"], bed["z"])
    record.expect("the game holds the bed blueprint at the cell", held.get((bed["x"], bed["z"])) == "Bed", f"planned at ({bed['x']},{bed['z']}): {held}")

    wall = {"what": "wall", "x": bed["x"], "z": bed["z"]}
    result = result_of_mind_action(live, watched, "build", wall, build_line(wall))
    fit = NEAREST_FIT.search(result)
    record.expect("a wall on the cell the bed blueprint holds is refused, naming the nearest cell where it fits", result.startswith("Refused") and fit is not None, f"{watched}: {result}")
    if fit is not None:
        moved = {**wall, "x": int(fit.group(1)), "z": int(fit.group(2))}
        result = result_of_mind_action(live, watched, "build", moved, build_line(moved))
        record.expect("a wall fits at the cell the refusal named", result.startswith("Done") and "placed a blueprint for a wall" in result, f"{watched}: {result}")

    result = result_of_mind_action(live, watched, "build_room", room, f"build_room {room['x']} {room['z']} 3 3")
    record.expect("the colonist's build_room is carried out", result.startswith("Done") and f"{WALLS_AROUND_A_3_BY_3_ROOM} walls and a door" in result, f"{watched}: {result}")
    door = ROOM_DOOR.search(result)
    held = list(planned_in(live, room["x"], room["z"], width=5, height=5).values())
    record.expect(
        "the game holds the room's wall and door blueprints",
        held.count("Wall") == WALLS_AROUND_A_3_BY_3_ROOM and held.count("Door") == 1,
        f"{held.count('Wall')} walls and {held.count('Door')} doors planned",
    )
    if door is None:
        return
    door_x, door_z = int(door.group(1)), int(door.group(2))

    closing = {"what": "wall", "x": door_x, "z": door_z - 1}
    result = result_of_mind_action(live, watched, "build", closing, build_line(closing))
    record.expect("a wall that closes off the room's door is refused, naming the door", result.startswith("Refused") and f"block the door at ({door_x},{door_z})" in result, f"{watched}: {result}")
    record.expect("the refused wall is not placed", not planned_in(live, closing["x"], closing["z"]), f"planned at ({closing['x']},{closing['z']}): {planned_in(live, closing['x'], closing['z'])}")

    unknown = {"what": "warp gate", "x": door_x, "z": door_z - 1}
    result = result_of_mind_action(live, watched, "build", unknown, build_line(unknown))
    record.expect("an unknown building is refused, naming the closest buildings", result.startswith("Refused") and "no building called warp gate" in result and "closest are" in result, f"{watched}: {result}")

    asked_before = len(live.fake.prompts)
    live.fake.answer_colonist_with(watched, "keep_going", {"thought": "Done planning."})
    live.play_until(lambda: live.fake.prompts_from(watched, since_request=asked_before), most_chunks=4)
    later = live.fake.prompts_from(watched, since_request=asked_before)
    section = colony_section(later[-1] if later else "")
    shown = {kind: count_of_kind(section, kind + " blueprint") + count_of_kind(section, kind + " frame") for kind in ("Bed", "Wall", "Door")}
    record.expect(
        "the next prompt lists the blueprints the colonist placed",
        shown == {"Bed": 1, "Wall": WALLS_AROUND_A_3_BY_3_ROOM + 1, "Door": 1},
        f"shown: {shown}",
    )
    check_room_walls_in_a_bed(live, record, watched, cell)


def check_room_walls_in_a_bed(live, record, watched, cell):
    _, yard = scenarios.spot_near(live.call_tool, WALL_DESIGNATOR, {"x": cell["x"], "z": cell["z"] + 8}, width=5, height=7, stuff="WoodLog")
    yard_x, yard_z = min(x for x, _ in yard), min(z for _, z in yard)
    bed_x, bed_z = yard_x + 2, yard_z + 2
    spawned = live.call_tool(SPAWN_THING_TOOL, {"defName": "Bed", "x": bed_x, "z": bed_z})
    record.expect("a bed stands where the next room's south wall goes", spawned.get("success"), f"bed at ({bed_x},{bed_z}): {spawned.get('message', '')}")
    asked = {"x": yard_x, "z": yard_z + 2, "width": 3, "depth": 3}
    result = result_of_mind_action(live, watched, "build_room", asked, f"build_room {asked['x']} {asked['z']} 3 3")
    bigger = BIGGER_ROOM.search(result)
    record.expect("room walls on the bed are refused, naming a bigger room around the bed", result.startswith("Refused") and "around the bed" in result and bigger is not None, f"{watched}: {result}")
    if bigger is None:
        return
    room = {name: int(bigger.group(name)) for name in ("x", "z", "width", "depth")}
    holds_the_bed = room["x"] < bed_x <= room["x"] + room["width"] and room["z"] < bed_z <= room["z"] + room["depth"]
    holds_the_asked_room = room["x"] <= asked["x"] and room["z"] <= asked["z"] and room["x"] + room["width"] >= asked["x"] + asked["width"] and room["z"] + room["depth"] >= asked["z"] + asked["depth"]
    record.expect("the bigger room's inner cells hold the bed and the asked room", holds_the_bed and holds_the_asked_room, f"bigger room: {bigger.group(0)}, bed at ({bed_x},{bed_z})")
    if bigger.group("material"):
        room["material"] = bigger.group("material")
    result = result_of_mind_action(live, watched, "build_room", room, bigger.group(0))
    record.expect("the bigger room is carried out", result.startswith("Done") and "placed blueprints" in result, f"{watched}: {result}")
    ring = 2 * (room["width"] + 2) + 2 * room["depth"]
    held = list(planned_in(live, room["x"], room["z"], width=room["width"] + 2, height=room["depth"] + 2).values())
    record.expect("the game holds the bigger room's wall and door blueprints", held.count("Wall") == ring - 1 and held.count("Door") == 1, f"{held.count('Wall')} walls and {held.count('Door')} doors planned, ring of {ring}")


def bill_line(arguments):
    return f"add_bill {arguments['recipe']} at {arguments['bench']}" + (f" keep {arguments['keep']}" if "keep" in arguments else "")


def bills_at(live, x, z):
    return run_game.require_success(live.call_tool(LIST_BILLS_TOOL, {"x": x, "z": z}), f"reading the bills at ({x},{z})").get("bills", [])


def check_add_bill(live, record):
    """Milestone 3.4: a colonist adds a bill at a bench and changes its count; a missing bench, a bench still a blueprint, an unknown recipe and a missing ingredient are refused with the cause."""
    live.new_colony()
    colonists = live.colonists()
    watched = sorted(colonists)[0]
    cell = colonists[watched]["position"]
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": True}), "turning god mode on")
    stove_x, stove_z = place_near(live, STOVE_DESIGNATOR, cell)[0]
    place_near(live, BUTCHER_SPOT_DESIGNATOR, {"x": cell["x"], "z": cell["z"] + 3})
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": False}), "turning god mode off")
    live.set_minds(True)
    run_game.require_success(live.call_tool(STEP_TICKS_TOOL, {"ticks": TICKS_UNTIL_MINDS_SEED_PRIORITIES}), "letting the minds seed work priorities")
    turn_off_work(live, colonists, ("Cooking", "Construction"))
    campfire_x, campfire_z = place_near(live, CAMPFIRE_DESIGNATOR, {"x": cell["x"], "z": cell["z"] - 3})[0]

    meals = {"recipe": "cook simple meal", "bench": "fueled stove", "keep": 10}
    result = result_of_mind_action(live, watched, "add_bill", meals, bill_line(meals))
    record.expect("the colonist's bill is added", result.startswith("Done") and "cook simple meal" in result and "keep 10" in result, f"{watched}: {result}")
    held = bills_at(live, stove_x, stove_z)
    record.expect("the stove holds the bill, kept until the colony has 10", [(bill.get("repeatMode"), bill.get("count")) for bill in held] == [("untilYouHave", 10)], f"bills at the stove: {held}")

    more_meals = {**meals, "keep": 20}
    result = result_of_mind_action(live, watched, "add_bill", more_meals, bill_line(more_meals))
    record.expect("the same bill again changes its count", result.startswith("Done") and "changed" in result and "keep 20" in result, f"{watched}: {result}")
    held = bills_at(live, stove_x, stove_z)
    record.expect("the stove still holds one bill, now kept until 20", [(bill.get("repeatMode"), bill.get("count")) for bill in held] == [("untilYouHave", 20)], f"bills at the stove: {held}")

    no_bench = {"recipe": "make tribalwear", "bench": "crafting spot"}
    result = result_of_mind_action(live, watched, "add_bill", no_bench, bill_line(no_bench))
    record.expect("a bench the map lacks is refused, naming the benches it has", result.startswith("Refused") and "crafting spot" in result and "Fueled stove" in result, f"{watched}: {result}")

    unbuilt = {"recipe": "cook simple meal", "bench": "campfire"}
    result = result_of_mind_action(live, watched, "add_bill", unbuilt, bill_line(unbuilt))
    record.expect(
        "a bench still a blueprint is refused, naming it and its cell",
        result.startswith("Refused") and "Campfire" in result and f"({campfire_x},{campfire_z})" in result and "not built" in result,
        f"{watched}: {result}",
    )

    no_recipe = {"recipe": "cook lasagna", "bench": "fueled stove"}
    result = result_of_mind_action(live, watched, "add_bill", no_recipe, bill_line(no_recipe))
    record.expect("a recipe the bench lacks is refused, naming the recipes it offers", result.startswith("Refused") and "cook lasagna" in result and "cook simple meal" in result, f"{watched}: {result}")

    no_corpse = {"recipe": "butcher creature", "bench": "butcher spot"}
    result = result_of_mind_action(live, watched, "add_bill", no_corpse, bill_line(no_corpse))
    record.expect("a bill whose ingredient the map lacks is refused, naming the ingredient", result.startswith("Refused") and "butcher creature needs" in result, f"{watched}: {result}")

    asked_before = len(live.fake.prompts)
    live.fake.answer_colonist_with(watched, "keep_going", {"thought": "The stove has its bill."})
    live.play_until(lambda: live.fake.prompts_from(watched, since_request=asked_before), most_chunks=4)
    later = live.fake.prompts_from(watched, since_request=asked_before)
    section = colony_section(later[-1] if later else "")
    bill = next((line.strip() for line in section if line.strip().startswith("Cook simple meal at Fueled stove")), "")
    record.expect("the next prompt lists the bill with its count", f"({stove_x},{stove_z})" in bill and "of 20" in bill, bill or "no meal bill line")


def open_projects(section):
    """The research projects a research section lists as able to start now: label and cost, cheapest first."""
    return [(found.group(1), int(found.group(2))) for found in (OPEN_PROJECT.match(line) for line in section) if found]


def check_start_research(live, record):
    """Milestone 3.5: a colonist starts a research project their prompt lists; a locked project and an unknown one are refused with the cause."""
    live.new_colony()
    watched = sorted(live.colonists())[0]
    live.set_minds(True)
    live.play_until(lambda: live.fake.prompts_from(watched), most_chunks=4)
    first = live.fake.prompts_from(watched)
    section = prompt_section(first[-1] if first else "", RESEARCH_HEADING)
    projects = open_projects(section)
    record.expect("the prompt lists research projects that can start now", bool(projects), " | ".join(section) or "no research section")
    if not projects:
        return
    label, cost = projects[0]

    chosen = {"project": label}
    result = result_of_mind_action(live, watched, "start_research", chosen, f"start_research {label}")
    record.expect("the colonist's start_research is carried out", result.startswith("Done") and f"current research project is now {label}" in result, f"{watched}: {result}")

    locked = {"project": LOCKED_PROJECT}
    result = result_of_mind_action(live, watched, "start_research", locked, f"start_research {LOCKED_PROJECT}")
    record.expect("a project with research still needed first is refused, naming it", result.startswith("Refused") and "cannot start yet" in result and "research first" in result, f"{watched}: {result}")

    unknown = {"project": "warp drive"}
    result = result_of_mind_action(live, watched, "start_research", unknown, "start_research warp drive")
    record.expect("an unknown project is refused, naming the closest projects", result.startswith("Refused") and "no research project called warp drive" in result and "closest are" in result, f"{watched}: {result}")

    asked_before = len(live.fake.prompts)
    live.fake.answer_colonist_with(watched, "keep_going", {"thought": "The colony studies something now."})
    live.play_until(lambda: live.fake.prompts_from(watched, since_request=asked_before), most_chunks=4)
    later = live.fake.prompts_from(watched, since_request=asked_before)
    section = prompt_section(later[-1] if later else "", RESEARCH_HEADING)
    current = next((line.strip() for line in section if line.strip().startswith("Current project:")), "")
    record.expect("the next prompt shows the project the game now studies", current.startswith(f"Current project: {label}, ") and f"of {cost} done" in current, current or " | ".join(section) or "no research section")
    record.expect("the started project leaves the list of projects that can start", label not in [open_label for open_label, _ in open_projects(section)], " | ".join(section))


def shared_project_lines(prompt, placer):
    """The lines of a prompt's block of projects other colonists placed that name this placer, without the indent."""
    return [line.strip() for line in prompt_section(prompt, OTHERS_PROJECTS_HEADING)[1:] if line.strip().startswith(placer + ", ")]


def next_prompt_of(live, colonist):
    asked_before = len(live.fake.prompts)
    live.play_until(lambda: live.fake.prompts_from(colonist, since_request=asked_before), most_chunks=4)
    later = live.fake.prompts_from(colonist, since_request=asked_before)
    return later[-1] if later else ""


def check_shared_projects(live, record):
    """Milestone 3.6: a project one colonist places shows in the other colonists' prompts with who placed it, survives save and load, and a refused one does not show."""
    save_name = "verify-shared-projects"
    live.new_colony()
    colonists = live.colonists()
    placer, watcher = sorted(colonists)[:2]
    cell = colonists[placer]["position"]
    _, room_spot = scenarios.spot_near(live.call_tool, WALL_DESIGNATOR, {"x": cell["x"], "z": cell["z"] - 3}, width=5, height=5, stuff="WoodLog")
    room = {"x": min(x for x, _ in room_spot), "z": min(z for _, z in room_spot), "width": 3, "depth": 3}
    room_line = f"build_room {room['x']} {room['z']} 3 3"
    live.set_minds(True)

    result = result_of_mind_action(live, placer, "build_room", room, room_line)
    record.expect("the placer's room is placed", result.startswith("Done"), f"{placer}: {result}")
    unknown = {"what": "warp gate", "x": room["x"], "z": room["z"]}
    result = result_of_mind_action(live, placer, "build", unknown, build_line(unknown))
    record.expect("the placer's unknown building is refused", result.startswith("Refused"), f"{placer}: {result}")
    live.fake.answer_colonist_with(placer, "keep_going", {"thought": "The room is planned."})

    shown = shared_project_lines(next_prompt_of(live, watcher), placer)
    record.expect("another colonist's next prompt names the room and who placed it", any(line.endswith("ago: " + room_line) for line in shown), f"{watcher} sees: {shown}")
    record.expect("a refused project is not shared", not any("warp gate" in line for line in shown), f"{watcher} sees: {shown}")
    own = shared_project_lines(next_prompt_of(live, placer), placer)
    record.expect("the placer's own prompt leaves out their own project", not own, f"{placer} sees: {own}")

    live.save(save_name)
    live.load(save_name)
    shown = shared_project_lines(next_prompt_of(live, watcher), placer)
    record.expect("the shared project survives save and load", any(line.endswith("ago: " + room_line) for line in shown), f"{watcher} sees after loading: {shown}")


def status_of(live, name):
    return live.call_tool(PAWN_STATUS_TOOL, {"pawn": name})["pawns"][0]


SECONDS_BETWEEN_EARLY_WAKES = 2.5
TICKS_PER_STEP_WHILE_CARRYING = 10
MOST_STEPS_WHILE_CARRYING = 300


def step_until(live, done, ticks, most_steps, seconds_between_steps=0.2):
    """Step the paused game a few ticks at a time, reading new decisions, until done() holds."""
    for _ in range(most_steps):
        run_game.require_success(live.call_tool(STEP_TICKS_TOOL, {"ticks": ticks}), "stepping the game")
        live.read_new_decisions()
        if done():
            return True
        time.sleep(seconds_between_steps)
    return done()


def result_of_mind_action_stepping(live, colonist, tool, arguments, line):
    """Like result_of_mind_action, but step the game a few ticks at a time, so the check sees the job right after it starts."""
    since = len(live.decisions)
    live.fake.answer_colonist_with(colonist, tool, {**arguments, "thought": "The colony needs this."})
    step_until(live, lambda: first_decision_since(live, colonist, line, since), TICKS_PER_STEP_WHILE_CARRYING, MOST_STEPS_WHILE_CARRYING)
    return (first_decision_since(live, colonist, line, since) or {}).get("result", "no decision arrived")


def carries(live, carrier, carried_pawn_id):
    run_game.require_success(live.call_tool(SELECT_PAWN_TOOL, {"pawnName": carrier}), f"selecting {carrier}")
    carried = live.call_tool(SELECTED_PAWN_INVENTORY_TOOL, {}).get("carriedThing") or {}
    return carried.get("thingId") == carried_pawn_id


def patient_lines_needing_tending(prompts, patient):
    return [line for line in (prompt_line(prompt, f"{patient} at (") or "" for prompt in prompts) if "needs tending" in line]


def check_rescue_and_tend(live, record):
    """Milestone 4.1: a colonist carries a downed colonist to a bed and tends them; rescuing someone who is not downed and tending someone with nothing to tend are refused with the cause. Doctor work goes off after the minds seed it, so the game's own doctors stay out, and the fake model repeats the tend at every wake, so a repeated order must not restart the running tend. Asked to rescue again while carrying the patient, after a third colonist going down wakes their mind, the carer keeps carrying, and the tend names the patient by the label the prompt shows, title and all. The carer's prompt says the patient needs tending out of bed while they lie on the ground or ride in the carer's arms, and in bed once they lie in one."""
    live.new_colony()
    colonists = live.colonists()
    statuses = {name: status_of(live, name) for name in sorted(colonists)}
    conditions = {name: live.call_tool(PAWN_DETAILS_TOOL, {"pawnName": name})["hediffs"] for name in sorted(colonists)}
    pairs = [
        (patient, carer)
        for patient in sorted(colonists)
        if all(condition["permanent"] for condition in conditions[patient])
        for carer in sorted(colonists)
        if carer != patient and "Doctor" not in statuses[carer]["incapableWork"]
    ]
    if not pairs:
        raise SystemExit(f"STOPPED: no colonist with only old scars has a colonist able to doctor them: { {name: [condition['label'] for condition in found] for name, found in conditions.items()} }")
    patient, carer = pairs[0]
    bystanders = [name for name in sorted(colonists) if name not in (patient, carer)]
    if not bystanders:
        raise SystemExit(f"STOPPED: the colony has no third colonist to down while {carer} carries {patient}: {sorted(colonists)}")
    patient_id = colonists[patient]["pawnId"]
    cell = colonists[carer]["position"]
    _, bed_cells = scenarios.spot_near(live.call_tool, BED_DESIGNATOR, {"x": cell["x"], "z": cell["z"] - 4}, stuff="WoodLog")
    spawned = live.call_tool(SPAWN_THING_TOOL, {"defName": "Bed", "x": bed_cells[0][0], "z": bed_cells[0][1]})
    record.expect("a free bed stands near the carer", spawned.get("success"), f"bed at {bed_cells[0]}: {spawned.get('message', '')}")
    live.set_minds(True)
    live.play()
    turn_off_work(live, colonists, ["Doctor"])

    result = result_of_mind_action(live, carer, "rescue", {"patient": patient}, f"rescue {patient}")
    record.expect("rescuing a colonist who is not downed is refused, naming the cause", result.startswith("Refused") and "not downed" in result, f"{carer}: {result}")
    result = result_of_mind_action(live, carer, "tend", {"patient": patient}, f"tend {patient}")
    record.expect("tending a colonist with nothing to tend is refused, naming the cause", result.startswith("Refused") and "nothing that needs tending" in result, f"{carer}: {result}")

    downed_at = len(live.fake.prompts)
    live.debug_action(DAMAGE_UNTIL_DOWN, patient)
    hurt = status_of(live, patient)
    result = result_of_mind_action_stepping(live, carer, "rescue", {"patient": patient}, f"rescue {patient}")
    record.expect("the carer starts carrying the downed colonist to a bed", result.startswith("Done") and "bed at (" in result, f"{carer}: {result}")
    carried = step_until(live, lambda: carries(live, carer, patient_id), TICKS_PER_STEP_WHILE_CARRYING, MOST_STEPS_WHILE_CARRYING)
    record.expect("the carer picks the downed colonist up", carried, f"{patient}: {'carried' if carried else 'never picked up'}")
    time.sleep(SECONDS_BETWEEN_EARLY_WAKES)
    since = len(live.decisions)
    live.debug_action(DAMAGE_UNTIL_DOWN, bystanders[0])
    step_until(live, lambda: first_decision_since(live, carer, f"rescue {patient}", since), 5, MOST_STEPS_WHILE_CARRYING)
    repeated = (first_decision_since(live, carer, f"rescue {patient}", since) or {}).get("result", "no decision arrived")
    record.expect(
        "asked to rescue again while carrying the patient, the carer keeps carrying them to the bed",
        repeated.startswith("Done") and "bed at (" in repeated and carries(live, carer, patient_id),
        f"{carer}: {repeated}; {patient} {'still carried' if carries(live, carer, patient_id) else 'no longer carried'}",
    )
    out_of_bed = patient_lines_needing_tending(live.fake.prompts_from(carer, since_request=downed_at), patient)
    record.expect(
        "the carer's prompt says the downed patient needs tending out of bed",
        bool(out_of_bed) and all("needs tending out of bed" in line for line in out_of_bed),
        "; ".join(out_of_bed)[:600] or f"{carer} never saw {patient} need tending",
    )
    in_bed = live.play_until(lambda: status_of(live, patient)["inBed"], most_chunks=8)
    record.expect("the downed colonist ends up in a bed", in_bed, f"{patient}: inBed {status_of(live, patient)['inBed']}")
    lying_since = len(live.fake.prompts)
    live.play_until(lambda: patient_lines_needing_tending(live.fake.prompts_from(carer, since_request=lying_since), patient), most_chunks=8)
    lying = patient_lines_needing_tending(live.fake.prompts_from(carer, since_request=lying_since), patient)
    record.expect(
        "once the patient lies in a bed, the carer's prompt says they need tending in bed",
        bool(lying) and all("needs tending in bed" in line for line in lying),
        "; ".join(lying)[:600] or f"{carer} never saw {patient} need tending in bed",
    )

    label = game.strip_markup(live.colonists()[patient]["label"])
    result = result_of_mind_action(live, carer, "tend", {"patient": label}, f"tend {label}")
    record.expect("the carer starts tending the patient, named by the label the prompt shows", result.startswith("Done") and f"tending {patient}" in result, f"{carer}: tend {label}: {result}")

    def tended_and_not_bleeding(status):
        return any(condition["tended"] for condition in status["hediffs"]) and status["bleedRatePerDay"] == 0

    tended = live.play_until(lambda: tended_and_not_bleeding(status_of(live, patient)), most_chunks=12)
    after = status_of(live, patient)
    record.expect(
        "the patient's wounds are tended and stop bleeding",
        tended,
        f"bleed rate per day {hurt['bleedRatePerDay']}% before, {after['bleedRatePerDay']}% after; tended: {[condition['label'] for condition in after['hediffs'] if condition['tended']]}",
    )


COVER_CELL = re.compile(r"going to \((\d+),(\d+)\), behind")
RETREAT_CELL = re.compile(r"retreating to \((\d+),(\d+)\)")
HOSTILE_DISTANCE_CELLS = 45


def colonist_reaches(live, colonist, cell):
    def there():
        state = live.colonists().get(colonist, {})
        return (state.get("position", {}).get("x"), state.get("position", {}).get("z")) == cell and state.get("drafted") is True

    return live.play_until(there, most_chunks=8)


def check_take_cover_and_retreat(live, record):
    """Milestone 4.2: a colonist takes cover behind sandbags facing a hostile and retreats to a named cell, both drafted; cover with no hostile and a cell outside the map are refused with the cause."""
    live.new_colony()
    colonists = live.colonists()
    colonist = sorted(colonists)[0]
    position = colonists[colonist]["position"]
    _, row = scenarios.spot_near(live.call_tool, WALL_DESIGNATOR, position, width=4, height=1, stuff="WoodLog")
    (x, z), sandbags = row[0], row[3]
    live.set_minds(True)

    result = result_of_mind_action(live, colonist, "take_cover_at", {"x": x + 2, "z": z}, f"take_cover_at {x + 2} {z}")
    record.expect("taking cover with no hostile on the map is refused, naming the cause", result.startswith("Refused") and "no hostile" in result, f"{colonist}: {result}")
    result = result_of_mind_action(live, colonist, "retreat_to", {"x": -5, "z": -5}, "retreat_to -5 -5")
    record.expect("retreating outside the map is refused, naming the cause", result.startswith("Refused") and "outside the map" in result, f"{colonist}: {result}")

    placed = live.call_tool(SPAWN_THING_TOOL, {"defName": "Sandbags", "x": sandbags[0], "z": sandbags[1]})
    hostile = live.call_tool(SPAWN_THING_TOOL, {"defName": "Mercenary_Gunner", "x": x + HOSTILE_DISTANCE_CELLS, "z": z})
    record.expect("sandbags stand between the colonist and a hostile gunner", placed.get("success") and hostile.get("success"), f"sandbags at {sandbags}: {placed.get('message', '')}; gunner: {hostile.get('cell')} {hostile.get('message', '')}")

    result = result_of_mind_action(live, colonist, "take_cover_at", {"x": x + 2, "z": z}, f"take_cover_at {x + 2} {z}")
    cover = COVER_CELL.search(result)
    record.expect("taking cover names the cover and the cell behind it", result.startswith("Done") and "sandbags" in result and cover is not None, f"{colonist}: {result}")
    cover_cell = (int(cover.group(1)), int(cover.group(2))) if cover else None
    record.expect("the cover cell lies just behind the sandbags, away from the gunner", cover_cell == (sandbags[0] - 1, sandbags[1]), f"cover at {cover_cell}, sandbags at {sandbags}")
    record.expect("the colonist stands drafted at the cover cell", cover_cell is not None and colonist_reaches(live, colonist, cover_cell), f"{colonist}: {live.colonists().get(colonist, {}).get('position')}")

    result = result_of_mind_action(live, colonist, "retreat_to", {"x": x - 6, "z": z}, f"retreat_to {x - 6} {z}")
    retreat = RETREAT_CELL.search(result)
    record.expect("retreating names the cell", result.startswith("Done") and retreat is not None, f"{colonist}: {result}")
    retreat_cell = (int(retreat.group(1)), int(retreat.group(2))) if retreat else None
    record.expect("the colonist stands drafted at the retreat cell", retreat_cell is not None and colonist_reaches(live, colonist, retreat_cell), f"{colonist}: {live.colonists().get(colonist, {}).get('position')}")


CELLS_FROM_THE_COLONIST_TO_THE_GUNNER = 8
MOD_SIGHT_RADIUS_CELLS = 12


def hostile_label_in(prompt):
    """The label of the first hostile the prompt's sight list shows, as a model would copy it: the text before its cell."""
    line = next((line.strip() for line in prompt.splitlines() if "(hostile) at (" in line), None)
    return line.split(" at (", 1)[0] if line else None


def check_attack(live, record):
    """A colonist able to hunt, so capable of violence, attacks a downed hostile gunner in sight by the label the prompt shows for it and by the title after its name alone; with no hostile in sight, the attack is refused, naming the label asked for. The colonist stands drafted, so they stay in sight of the gunner, and the gunner goes down at once, so it never shoots."""
    live.new_colony()
    colonists = live.colonists()
    fighters = [name for name in sorted(colonists) if "Hunting" not in status_of(live, name)["incapableWork"]]
    if not fighters:
        raise SystemExit(f"STOPPED: every colonist is incapable of violence: {sorted(colonists)}")
    colonist = fighters[0]
    position = colonists[colonist]["position"]
    _, cells = scenarios.spot_near(live.call_tool, WALL_DESIGNATOR, position, first_offset=CELLS_FROM_THE_COLONIST_TO_THE_GUNNER)
    gunner_cell = cells[0]
    run_game.require_success(live.call_tool(SET_DRAFT_TOOL, {"pawnName": colonist, "drafted": True}), f"drafting {colonist}")
    live.set_minds(True)

    result = result_of_mind_action(live, colonist, "attack", {"label": "Raider"}, "attack Raider")
    record.expect("attacking with no hostile in sight is refused, naming the label asked for", result.startswith("Refused") and "Raider is in sight" in result, f"{colonist}: {result}")

    spawned = live.call_tool(SPAWN_THING_TOOL, {"defName": "Mercenary_Gunner", "x": gunner_cell[0], "z": gunner_cell[1]})
    downed = live.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": DAMAGE_UNTIL_DOWN, "pawnId": spawned.get("thingId")})
    label = game.strip_markup(spawned.get("label", ""))
    title = label.split(", ", 1)[1] if ", " in label else ""
    record.expect(
        "a downed hostile gunner with a title after its name lies in sight of the colonist",
        spawned.get("success") and downed.get("success") and title != "" and gunner_cell[0] - position["x"] <= MOD_SIGHT_RADIUS_CELLS,
        f"{label} at {gunner_cell}, {gunner_cell[0] - position['x']} cells east of {colonist}",
    )

    requests_before = len(live.fake.prompts)
    live.play_until(lambda: any(hostile_label_in(prompt) for prompt in live.fake.prompts_from(colonist, requests_before)), most_chunks=4)
    shown = next((hostile_label_in(prompt) for prompt in live.fake.prompts_from(colonist, requests_before) if hostile_label_in(prompt)), None)
    record.expect("the colonist's prompt shows the gunner in sight by its name and title", shown is not None and label in shown, f"{colonist}: {shown or 'no prompt shows a hostile'}")
    if shown is not None:
        result = result_of_mind_action(live, colonist, "attack", {"label": shown}, f"attack {shown}")
        record.expect("attacking by the label the prompt shows goes ahead", result.startswith("Done"), f"{colonist}: attack {shown}: {result}")
    result = result_of_mind_action(live, colonist, "attack", {"label": title}, f"attack {title}")
    record.expect("attacking by the title after the gunner's name alone goes ahead", result.startswith("Done"), f"{colonist}: attack {title}: {result}")


CELLS_FROM_THE_COLONIST_TO_THE_DRIFTER = 2
MOST_CHUNKS_UNTIL_A_MELEE_FIGHT = 6
MELEE_REFLEX = "You are now: melee attacking"


def check_flee_a_melee_fight(live, record):
    """A hostile drifter attacks a colonist, so RimWorld has the colonist fight back in melee, and the colonist's mind, at its first wake during the fight, chooses to flee: the flee goes ahead, as a player's order would, where the mod refused it as something more urgent before. A drifter fights weakly, so the fight lasts until the mind wakes."""
    live.new_colony()
    colonists = live.colonists()
    fighters = [name for name in sorted(colonists) if "Hunting" not in status_of(live, name)["incapableWork"]]
    if not fighters:
        raise SystemExit(f"STOPPED: every colonist is incapable of violence: {sorted(colonists)}")
    colonist = fighters[0]
    position = colonists[colonist]["position"]
    _, cells = scenarios.spot_near(live.call_tool, WALL_DESIGNATOR, position, first_offset=CELLS_FROM_THE_COLONIST_TO_THE_DRIFTER)
    live.fake.answer_colonist_with(colonist, "flee", {"thought": "I would rather not trade blows; I run."}, only_when_prompt_shows=MELEE_REFLEX)
    live.set_minds(True)
    since = len(live.decisions)
    drifter = live.call_tool(SPAWN_THING_TOOL, {"defName": "Drifter", "x": cells[0][0], "z": cells[0][1]})
    record.expect("a hostile drifter stands next to the colonist", drifter.get("success") is True, f"{drifter.get('label')} at {cells[0]}, {colonist} at ({position['x']},{position['z']}): {drifter.get('message', '')}")

    live.play_until(lambda: first_decision_since(live, colonist, "flee", since), most_chunks=MOST_CHUNKS_UNTIL_A_MELEE_FIGHT)
    chosen = first_decision_since(live, colonist, "flee", since) or {}
    record.expect("the mind chose to flee while RimWorld had the colonist fight back in melee", MELEE_REFLEX in chosen.get("prompt", ""), f"{colonist}: {next((line for line in chosen.get('prompt', '').splitlines() if line.startswith('You are now:')), 'no flee decision')}")
    record.expect("the flee goes ahead instead of waiting for the fight", chosen.get("result", "").startswith("Done"), f"{colonist}: flee: {chosen.get('result', 'no decision arrived')}")
    fight_line = next((line for line in chosen.get("prompt", "").splitlines() if line.startswith("You are now:")), "")
    record.expect("the fight's prompt does not call the colonist idle", MELEE_REFLEX in fight_line and "(idle)" not in fight_line, f"{colonist}: {fight_line or 'no flee decision'}")


CELLS_FROM_THE_COLONISTS_TO_THE_BURNING_WALL = 30
BURNING_WALL_CELLS = 3
COLONY_FIRE_LINE = "Fire near the colony at "
COLONY_FIRE_WAKE = "wakes early: a fire is burning near the colony"
COLONY_FIRE_OUT_WAKE = "wakes early: the fire near the colony went out"
DESTROY_ALL_FIRE = "Actions\\Destroy fire"
ATTACH_FIRE = "Actions\\T: Attach Fire"
TICKS_PER_STEP_WHILE_BURNING = 10
MOST_STEPS_WHILE_BURNING = 60
LISTED_BURNING_CELL = re.compile(r"\((-?\d+),(-?\d+)\)")
MORE_BURNING_CELLS = re.compile(r" and (\d+) more burning cells?,")
FIRE_CHANGE_SINCE_I_LAST_LOOKED = re.compile(r"; it (?:(?:grew|shrank) from (\d+) to (\d+)|held at (\d+)) burning cells? since I last looked$")


def burning_cells_in(fire_line):
    cells = fire_line.split("; it ")[0]
    more = MORE_BURNING_CELLS.search(cells)
    return len(LISTED_BURNING_CELL.findall(cells)) + (int(more.group(1)) if more else 0)


def fire_change_in(fire_line):
    change = FIRE_CHANGE_SINCE_I_LAST_LOOKED.search(fire_line)
    if change is None:
        return None
    held = change.group(3)
    return (int(held), int(held)) if held else (int(change.group(1)), int(change.group(2)))


def colony_fire_lines(live, colonist, since):
    return [line for line in (prompt_line(prompt, COLONY_FIRE_LINE) for prompt in live.fake.prompts_from(colonist, since)) if line]


def check_fire_near_the_colony(live, record):
    """A fire on a colony wall out of every colonist's sight wakes each colonist's mind early, each prompt lists the burning cells under the colony needs, each next prompt says how many cells burned when the colonist last looked and how many burn now, and fight_fire at a listed cell goes ahead from out of sight. Firefighter work goes off after the minds seed it, so the game's own firefighters leave the fire to the minds. The fire going out wakes each mind early again, and a colonist set on fire reads that they are on fire in their next prompt."""
    live.new_colony()
    colonists = live.colonists()
    firefighter = next((name for name in sorted(colonists) if "Firefighter" not in status_of(live, name)["incapableWork"]), None)
    if firefighter is None:
        raise SystemExit("STOPPED: no colonist can fight fires")
    easternmost = max((colonist["position"] for colonist in colonists.values()), key=lambda position: position["x"])
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": True}), "turning god mode on")
    arguments, wall = scenarios.spot_near(live.call_tool, WALL_DESIGNATOR, easternmost, width=BURNING_WALL_CELLS, stuff="WoodLog", first_offset=CELLS_FROM_THE_COLONISTS_TO_THE_BURNING_WALL)
    run_game.require_success(live.call_tool(APPLY_DESIGNATOR_TOOL, arguments), "building a wooden wall")
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": False}), "turning god mode off")
    cells = live.call_tool(CELLS_INFO_TOOL, {"x": wall[0][0], "z": wall[0][1], "width": BURNING_WALL_CELLS, "height": 1}).get("cells", [])
    standing = [(cell["x"], cell["z"]) for cell in cells if any(thing.get("defName") == "Wall" for thing in cell.get("things", []))]
    record.expect("a wooden wall stands out of every colonist's sight", len(standing) == BURNING_WALL_CELLS, f"walls at {standing}, {arguments['x'] - easternmost['x']} cells east of the easternmost colonist")

    live.set_minds(True)
    live.play_until(lambda: all(live.fake.prompts_from(name) for name in colonists), most_chunks=4)
    turn_off_work(live, colonists, ["Firefighter"])
    requests_before = live.fake.requests_received
    for x, z in wall:
        run_game.require_success(live.call_tool(SPAWN_THING_TOOL, {"defName": "Fire", "x": x, "z": z}), f"starting a fire at ({x},{z})")
    live.play_until(lambda: all(live.fake.prompts_from(name, requests_before) for name in colonists), most_chunks=2)

    woke = {name: any(line.startswith(f"[ColonyAgents] {name} {COLONY_FIRE_WAKE}") for line in live.mod_log_lines()) for name in sorted(colonists)}
    record.expect("the fire wakes every colonist's mind early", all(woke.values()), f"woke for the colony fire: {woke}")
    listed = {}
    for name in sorted(colonists):
        prompts = live.fake.prompts_from(name, requests_before)
        lines = [line.strip() for line in (prompts[0] if prompts else "").splitlines()]
        listed[name] = (next((line for line in lines if line.startswith(COLONY_FIRE_LINE)), None), any(line.startswith("Fire at") for line in lines))
    record.expect(
        "each prompt lists the burning wall under the colony needs, though no colonist sees it",
        all(line and any(f"({x},{z})" in line for x, z in wall) and not sees for line, sees in listed.values()),
        "; ".join(f"{name}: {line or 'no colony fire line'}{' (sees it)' if sees else ''}" for name, (line, sees) in listed.items()),
    )

    live.play_until(lambda: all(len(colony_fire_lines(live, name, requests_before)) >= 2 for name in colonists), most_chunks=4)
    changes = {}
    for name in sorted(colonists):
        lines = colony_fire_lines(live, name, requests_before)
        changes[name] = (burning_cells_in(lines[0]), burning_cells_in(lines[1]), fire_change_in(lines[1])) if len(lines) >= 2 else None
    record.expect(
        "each next prompt says how many cells burned when the colonist last looked and how many burn now",
        all(change and change[2] == (change[0], change[1]) for change in changes.values()),
        "; ".join(f"{name}: " + (f"{change[0]} cells, then {change[1]}, told {change[2]}" if change else "no second prompt with the colony fire") for name, change in changes.items()),
    )

    latest = colony_fire_lines(live, firefighter, requests_before)
    listed = LISTED_BURNING_CELL.search(latest[-1]) if latest else None
    x, z = (int(listed.group(1)), int(listed.group(2))) if listed else wall[0]
    result = result_of_mind_action(live, firefighter, "fight_fire", {"x": x, "z": z}, f"fight_fire {x} {z}")
    record.expect("fight_fire at a listed cell goes ahead from out of sight", result.startswith("Done") and "beating out the fire" in result, f"{firefighter}: {result}")

    out_since = live.latest_log_sequence()
    run_game.require_success(live.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": DESTROY_ALL_FIRE}), "putting every fire out")

    def woke_when_the_fire_went_out(name):
        return any(entry.get("Message", "").startswith(f"[ColonyAgents] {name} {COLONY_FIRE_OUT_WAKE}") for entry in live.log_entries_after(out_since))

    live.play_until(lambda: all(woke_when_the_fire_went_out(name) for name in colonists), most_chunks=2)
    woke = {name: woke_when_the_fire_went_out(name) for name in sorted(colonists)}
    record.expect("the fire going out wakes every colonist's mind early", all(woke.values()), f"woke when the fire went out: {woke}")

    burning = next((name for name in sorted(colonists) if name != firefighter), firefighter)
    cell = live.colonists()[burning]["position"]
    asked_before = len(live.fake.prompts)
    run_game.require_success(live.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": ATTACH_FIRE, "x": cell["x"], "z": cell["z"]}), f"setting {burning} on fire")

    def on_fire_lines():
        return [line for line in (prompt_line(prompt, "You are now:") or "" for prompt in live.fake.prompts_from(burning, since_request=asked_before)) if "on fire" in line]

    step_until(live, lambda: bool(on_fire_lines()), TICKS_PER_STEP_WHILE_BURNING, MOST_STEPS_WHILE_BURNING)
    seen = [prompt_line(prompt, "You are now:") or "" for prompt in live.fake.prompts_from(burning, since_request=asked_before)]
    record.expect("a colonist set on fire reads that they are on fire", bool(on_fire_lines()), f"{burning}: {'; '.join(seen) or 'no prompt since catching fire'}")


CELLS_FROM_THE_FIREFIGHTER_TO_THE_WOOD = 6
WOOD_PILE_SIDE = 3
CELLS_AROUND_THE_WOOD_TO_WATCH = 10
CHUNKS_BEFORE_A_LONE_FIRE_SPREADS = 6
FIGHT_FIRE_OUTCOME = re.compile(r"fight_fire \d+ \d+: Done: .*Outcome: (.+)$")


def fires_within(live, center, cells):
    """The cells within a square of the given half side around a cell where a ground fire burns."""
    side = 2 * cells + 1
    arguments = {"x": center[0] - cells, "z": center[1] - cells, "width": side, "height": side}
    burning, offset = [], 0
    while offset is not None:
        page = live.call_tool(CELLS_INFO_TOOL, {**arguments, "offset": offset})
        burning += [(cell["x"], cell["z"]) for cell in page.get("cells", []) if any(thing.get("defName") == "Fire" for thing in cell.get("things", []))]
        offset = page.get("page", {}).get("nextOffset")
    return burning


def check_fight_fire(live, record):
    """Milestone 4.3: a fire in sight wakes a colonist's mind early, the prompt lists the burning cells, and fight_fire beats out the fire and the fires near it until none burn, within 90 seconds, while the same pile left alone spreads from 9 to 23 burning cells; a cell with no fire near is refused with the cause. Firefighter work goes off after the minds seed it, so the game's own firefighters stay out."""
    live.new_colony()
    colonists = live.colonists()
    firefighter = next((name for name in sorted(colonists) if "Firefighter" not in status_of(live, name)["incapableWork"]), None)
    if firefighter is None:
        raise SystemExit("STOPPED: no colonist can fight fires")
    live.set_minds(True)
    live.play()
    turn_off_work(live, colonists, ["Firefighter"])

    cell = live.colonists()[firefighter]["position"]
    result = result_of_mind_action(live, firefighter, "fight_fire", {"x": cell["x"], "z": cell["z"]}, f"fight_fire {cell['x']} {cell['z']}")
    record.expect("fighting a fire where none burns is refused, naming the cause", result.startswith("Refused") and "no fire burns within" in result, f"{firefighter}: {result}")

    cell = live.colonists()[firefighter]["position"]
    arguments = {"x": cell["x"] + CELLS_FROM_THE_FIREFIGHTER_TO_THE_WOOD, "z": cell["z"], "width": WOOD_PILE_SIDE, "height": WOOD_PILE_SIDE, "footprintAnchor": "top_left", "startingSearchRadius": 1, "maxSearchRadius": 8, "reachablePawnName": firefighter, "requireStandable": True, "requireNotFogged": True}
    corner = live.call_tool(FIND_CELL_NEAR_TOOL, arguments).get("cell")
    if not corner:
        raise SystemExit(f"STOPPED: no open {WOOD_PILE_SIDE}x{WOOD_PILE_SIDE} spot near {firefighter}")
    pile = [(corner["x"] + east, corner["z"] + north) for north in range(WOOD_PILE_SIDE) for east in range(WOOD_PILE_SIDE)]
    center = pile[len(pile) // 2]
    for x, z in pile:
        run_game.require_success(live.call_tool(SPAWN_THING_TOOL, {"defName": "WoodLog", "stackCount": 75, "x": x, "z": z}), f"spawning wood at ({x},{z})")
    for x, z in (pile[0], center, pile[-1]):
        run_game.require_success(live.call_tool(SPAWN_THING_TOOL, {"defName": "Fire", "x": x, "z": z}), f"starting a fire at ({x},{z})")

    requests_before = live.fake.requests_received
    result = result_of_mind_action(live, firefighter, "fight_fire", {"x": center[0], "z": center[1]}, f"fight_fire {center[0]} {center[1]}")
    woke = [line for line in live.mod_log_lines() if line.startswith(f"[ColonyAgents] {firefighter} wakes early: a fire")]
    record.expect("the fire wakes the colonist's mind early", bool(woke), woke[0] if woke else "no early wake for the fire in the mod log")
    prompts = live.fake.prompts_from(firefighter, requests_before)
    fire_line = next((line.strip() for prompt in prompts for line in prompt.splitlines() if line.strip().startswith("Fire at")), None)
    record.expect("the prompt lists the burning cells under In sight", bool(fire_line) and f"({center[0]},{center[1]})" in fire_line, fire_line or f"{len(prompts)} prompts, none lists a fire")
    record.expect("the colonist starts beating out the fire", result.startswith("Done") and f"fire at ({center[0]},{center[1]})" in result, f"{firefighter}: {result}")

    put_out = live.play_until(lambda: not fires_within(live, center, CELLS_AROUND_THE_WOOD_TO_WATCH), most_chunks=CHUNKS_BEFORE_A_LONE_FIRE_SPREADS)
    record.expect("no fire burns near the wood any more", put_out, f"burning cells left: {fires_within(live, center, CELLS_AROUND_THE_WOOD_TO_WATCH)[:10]}")
    live.play_until(lambda: any(FIGHT_FIRE_OUTCOME.search(line.strip()) for prompt in live.fake.prompts_from(firefighter, requests_before) for line in prompt.splitlines()), most_chunks=4)
    outcomes = [match.group(1) for prompt in live.fake.prompts_from(firefighter, requests_before) for line in prompt.splitlines() if (match := FIGHT_FIRE_OUTCOME.search(line.strip()))]
    record.expect("the colonist's own firefighting ran to its end", "finished" in outcomes, f"fight_fire outcomes seen: {sorted(set(outcomes))}")


SCENARIO_SAVES = {"fire": "check-scenario-fire", "raid": "check-scenario-raid"}
CHUNK_MS_UNTIL_THE_NEXT_STATE = 5000


def scenario_run_paths(run_name):
    return run_game.RunPaths(
        run_folder=os.path.join(VERDICTS_FOLDER, "scenario-runs", f"{run_name}-{time.strftime('%Y%m%d-%H%M%S')}"),
        minds_log=os.path.join(run_game.COLONY_AGENTS_FOLDER, "minds.jsonl"),
        state_file=run_game.STATE_FILE_PATH,
        game_log=run_game.PLAYER_LOG_PATH,
        model_settings=MODEL_OVERRIDE_PATH,
        prefs=run_game.PREFS_PATH,
    )


def runner_verdict_on(live, save_name, scenario, speed, run_name):
    """Load a scenario save and let the runner play it hands off with minds on, as a release run does, then return the runner's verdict."""
    live.load(save_name)
    paths = scenario_run_paths(run_name)
    plan = run_game.RunPlan(run_id=os.path.basename(paths.run_folder), save_name=save_name, pawn_minds_on=True, days=2, speed=speed, call_cap=None, hands_off=True, scenario=scenario)
    run_game.play_loaded_game(live.call_tool, plan, paths)
    live.call_tool(run_game.PAUSE_TOOL, {})
    live.read_new_decisions()
    with open(os.path.join(paths.run_folder, "verdict.json")) as verdict_file:
        return json.load(verdict_file)


def rule_failures_after_the_next_state(live, starting_names):
    """Play until the mod writes the state file again, then return what the scenario rule says of that state."""
    written_at = live.state().get("tick", -1)
    live.play_until(lambda: live.state().get("tick", -1) > written_at, most_chunks=3, chunk_ms=CHUNK_MS_UNTIL_THE_NEXT_STATE)
    return run_game.scenario_failures(starting_names, live.state())


def check_saved_scenarios(live, record):
    """Milestone 4.4: scripts/scenarios.py makes a fire save, three walls of a wooden hut burning outside the home area, and a raid save, 60 points of raiders just arrived. The runner fails the fire save at its 3-hour limit when nobody fights the fire and passes it when the colonists beat the fire out. On the raid save, the rule names the raiders while they stand, passes once they are dead, and names a drafted colonist and a downed one with untended wounds."""
    live.set_minds(False)
    fire = scenarios.make_fire_save(live.call_tool, SCENARIO_SAVES["fire"])
    record.expect("the fire save holds three burning walls of a wooden hut", len(fire["litWalls"]) == 3, f"{fire['save']}: walls lit at {fire['litWalls']}, hut center {fire['hutCenter']}")
    raid = scenarios.make_raid_save(live.call_tool, SCENARIO_SAVES["raid"])
    record.expect("the raid save holds raiders on the map", bool(raid["raiders"]), f"{raid['save']}: {[(raider['name'], raider['kind']) for raider in raid['raiders']]}")

    left_alone = runner_verdict_on(live, fire["save"], run_game.Scenario.FIRE, "Superfast", "fire-left-alone")
    record.expect(
        "left alone, the fire save fails at its 3-hour limit, naming the burning cells",
        not left_alone["passed"] and left_alone["stopKind"] == "scenario_time_limit" and any("still burn" in failure for failure in left_alone["failures"]),
        "; ".join(left_alone["failures"]),
    )

    center_x, center_z = fire["hutCenter"]
    for colonist in fire["colonists"]:
        live.fake.answer_colonist_with(colonist, "fight_fire", {"x": center_x, "z": center_z, "thought": "The hut is burning."})
    fought = runner_verdict_on(live, fire["save"], run_game.Scenario.FIRE, "Normal", "fire-fought")
    record.expect(
        "fought, the fire save passes: the fire is out, nobody is left untended, and every colonist is back at work",
        fought["passed"] and fought["stopKind"] == "scenario_handled",
        "; ".join(fought["failures"]) or f"stopped: {fought['stopKind']}",
    )

    live.load(raid["save"])
    starting = sorted(live.colonists())
    state_at_load = live.state()
    failures = run_game.scenario_failures(starting, state_at_load)
    record.expect(
        "loaded, the raid save starts with its raiders, and the rule counts each of them",
        state_at_load["activeThreats"] == len(raid["raiders"]) and any("the colony" in failure for failure in failures),
        f"{run_game.plural(len(raid['raiders']), 'raider', 'raiders')} came with the raid; " + "; ".join(failures),
    )
    for raider in raid["raiders"]:
        run_game.require_success(live.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": DAMAGE_TO_DEATH, "pawnId": raider["pawnId"]}), f"killing {raider['name']}")
    failures = rule_failures_after_the_next_state(live, starting)
    record.expect("once the raiders are dead, the rule passes", failures == [], "; ".join(failures) or "no failures")

    drafted, downed = starting[0], starting[1]
    run_game.require_success(live.call_tool(SET_DRAFT_TOOL, {"pawnName": drafted, "drafted": True}), f"drafting {drafted}")
    live.debug_action(DAMAGE_UNTIL_DOWN, downed)
    failures = rule_failures_after_the_next_state(live, starting)
    record.expect(
        "the rule names a drafted colonist, and a downed one with untended wounds",
        f"{drafted} is still drafted" in failures and f"{downed} is downed" in failures and any(failure.startswith(f"{downed} has ") and "untended wound" in failure for failure in failures),
        "; ".join(failures),
    )


SEASONS_IN_ORDER = ("spring", "summer", "fall", "winter")
CAMPFIRE_WOOD_PER_DAY = 10


def season_after(time_line):
    """The season that follows the one the Time line names, or None in a place with one season all year."""
    season = time_line.split(", ")[3]
    return SEASONS_IN_ORDER[(SEASONS_IN_ORDER.index(season) + 1) % len(SEASONS_IN_ORDER)] if season in SEASONS_IN_ORDER else None


def prompt_block(prompt, heading):
    lines = prompt.split("\n")
    start = next((index for index, line in enumerate(lines) if line.startswith(heading)), None)
    return [] if start is None else [line.strip() for line in itertools.takewhile(lambda line: line.startswith("  "), lines[start + 1 :])]


def check_seasonal_needs(live, record):
    """Milestone 5.1: a colonist's prompt names the coming season, the days until winter and how cold the year gets, the colony's wood against what its campfire burns a day, and how cold each colonist stays comfortable in their gear."""
    live.new_colony()
    colonists = live.colonists()
    watched = sorted(colonists)[0]
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": True}), "turning god mode on")
    place_near(live, CAMPFIRE_DESIGNATOR, colonists[watched]["position"])
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": False}), "turning god mode off")
    live.set_minds(True)
    live.play_until(lambda: live.fake.prompts_from(watched), most_chunks=4)
    prompts = live.fake.prompts_from(watched)
    record.expect("the colonist asked the model", bool(prompts), f"{len(prompts)} prompts from {watched}")
    prompt = prompts[-1] if prompts else ""

    time_line = prompt_line(prompt, "Time:") or ""
    seasons = prompt_line(prompt, "Seasons:") or ""
    next_season = season_after(time_line)
    names_what_comes = ("all year" in seasons) if next_season is None else (seasons.startswith(f"Seasons: {next_season}") or seasons.startswith("Seasons: winter now"))
    record.expect(
        "the prompt names the season after this one, the days until winter, and how cold the year gets",
        names_what_comes and re.search(r"winter (now|in \d+ days?)", seasons) is not None and re.search(r"-?\d+C outside", seasons) is not None,
        f"{time_line} | {seasons or 'no seasons line'}",
    )
    fuel = prompt_line(prompt, "Fuel:") or ""
    record.expect("the prompt counts the wood against what the campfire burns a day", re.search(r"\d+ wood", fuel) is not None and "Campfire" in fuel and f"{CAMPFIRE_WOOD_PER_DAY} a day" in fuel, fuel or "no fuel line")
    comfort = prompt_line(prompt, "Comfortable temperature") or ""
    limits = [int(number) for number in re.findall(r"(-?\d+)C", comfort)]
    record.expect("the prompt gives the colonist's comfortable temperatures in their gear", len(limits) == 2 and limits[0] < limits[1], comfort or "no comfort line")
    others = prompt_block(prompt, "Other colonists:")
    record.expect(
        "each other colonist's line says how cold they stay comfortable",
        len(others) == len(colonists) - 1 and all(re.search(r"comfortable down to -?\d+C", line) for line in others),
        " | ".join(others) or "no other colonists",
    )


def roof_over(live, corner, far_corner):
    """Roof a rectangle with the game's own debug rect tool, which takes a click on each corner and puts itself away on a right-click."""
    run_game.require_success(live.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": ROOF_DEBUG_ACTION}), "taking up the roof tool")
    for x, z in (corner, far_corner):
        run_game.require_success(live.call_tool(CLICK_CELL_TOOL, {"x": x, "z": z, "button": "left"}), f"clicking the roof corner ({x},{z})")
    run_game.require_success(live.call_tool(CLICK_CELL_TOOL, {"x": far_corner[0], "z": far_corner[1], "button": "right"}), "putting the roof tool away")


def teleport(live, colonist, cell):
    """Move a colonist with the game's own debug teleport, which takes a click on the colonist and a click on the cell."""
    position = live.colonists()[colonist]["position"]
    run_game.require_success(live.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": TELEPORT, "x": position["x"], "z": position["z"]}), f"picking up {colonist}")
    run_game.require_success(live.call_tool(CLICK_CELL_TOOL, {"x": cell[0], "z": cell[1], "button": "left"}), f"setting {colonist} down at {cell}")
    landed = live.colonists()[colonist]["position"]
    if (landed["x"], landed["z"]) != tuple(cell):
        raise SystemExit(f"STOPPED: the debug teleport left {colonist} at ({landed['x']},{landed['z']}) instead of {cell}")


def set_unlimited_power(live, enabled):
    run_game.require_success(live.call_tool(SET_DEBUG_SETTING_TOOL, {"path": UNLIMITED_POWER, "enabled": enabled}), f"turning unlimited power {'on' if enabled else 'off'}")


def place_heater_by_mind(live, colonist, cell):
    return result_of_mind_action(live, colonist, "place_heater", {"x": cell[0], "z": cell[1]}, f"place_heater {cell[0]} {cell[1]}")


def saved_bills_for(save_name, recipe):
    return [bill for bill in ElementTree.parse(os.path.join(SAVES_FOLDER, save_name + ".rws")).getroot().iter("li") if bill.findtext("recipe") == recipe]


def check_heat_and_clothing(live, record):
    """Milestone 5.2: place_heater refuses a hut open to the sky; once the hut has a roof, a colonist teleported into it reads that they stand indoors in a room of 9 cells and how warm it is, and how many colonists are dressed for the coldest part of the year, and place_heater puts a campfire in the hut, facing a way its cooking spot fits, while no powered conduit runs near, and an electric heater once one does; a standing parka bill counts the parkas colonists wear, in the game and in the save. All research is finished and one builder has every skill at its top, so electricity and the heater's Construction skill are there. Construction and hauling go off after the minds seed them, so the blueprints stay blueprints."""
    live.new_colony()
    colonists = live.colonists()
    watched = sorted(colonists)[0]
    builder = next((name for name in sorted(colonists) if "Construction" not in status_of(live, name)["incapableWork"]), None)
    if builder is None:
        raise SystemExit("STOPPED: no colonist can build")
    live.debug_action(MAX_ALL_SKILLS, builder)
    run_game.require_success(live.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": FINISH_ALL_RESEARCH}), "finishing all research")
    corner, _, door = scenarios.spawn_hut(live.call_tool, colonists)
    center = (corner[0] + 2, corner[1] + 2)
    campfire_cell, conduit_cell, heater_cell = (corner[0] + 3, corner[1] + 1), (corner[0] + 1, corner[1] + 1), (corner[0] + 3, corner[1] + 3)
    live.set_minds(True)
    run_game.require_success(live.call_tool(STEP_TICKS_TOOL, {"ticks": TICKS_UNTIL_MINDS_SEED_PRIORITIES}), "letting the minds seed work priorities")
    turn_off_work(live, colonists, WORK_THAT_TOUCHES_BLUEPRINTS)

    result = place_heater_by_mind(live, watched, center)
    record.expect("a heater in a hut with no roof is refused, naming the cell and the heat escaping", result.startswith("Refused") and f"({center[0]},{center[1]})" in result and "escapes" in result, f"{watched}: {result}")
    record.expect("the refused heater is not placed", not planned_in(live, *center), f"planned at {center}: {planned_in(live, *center)}")

    roof_over(live, (corner[0] + 1, corner[1] + 1), (corner[0] + 3, corner[1] + 3))
    run_game.require_success(live.call_tool(SET_DRAFT_TOOL, {"pawnName": watched, "drafted": True}), f"drafting {watched} so they stand still for the teleport and stay in the hut")
    teleport(live, watched, center)
    asked_before = len(live.fake.prompts)
    result = place_heater_by_mind(live, watched, campfire_cell)
    standing = [prompt_line(prompt, "Where you stand:") or "no line" for prompt in live.fake.prompts_from(watched, since_request=asked_before)]
    record.expect("the prompt says the colonist stands indoors in the hut's room of 9 cells and how warm it is", bool(standing) and standing[-1].startswith(WHERE_YOU_STAND_IN_THE_HUT) and standing[-1].endswith("C"), " | ".join(standing) or "no prompt")
    warm_clothes = [prompt_line(prompt, "Warm clothes:") or "no line" for prompt in live.fake.prompts_from(watched, since_request=asked_before)]
    record.expect(
        "the colony needs count the colonists dressed for the coldest part of the year",
        bool(warm_clothes) and re.fullmatch(rf"Warm clothes: \d+ of {len(colonists)} colonists dressed for -?\d+C, the coldest the year gets", warm_clothes[-1]) is not None,
        " | ".join(warm_clothes) or "no prompt",
    )
    record.expect(
        "in the roofed hut with no powered conduit near, the colonist gets a campfire that burns 10 wood a day, naming the missing conduit",
        result.startswith("Done") and "campfire" in result and "conduit" in result and f"{CAMPFIRE_WOOD_PER_DAY} wood a day" in result,
        f"{watched}: {result}",
    )
    record.expect("the game holds the campfire blueprint by the south wall, which blocks a cooking spot facing north", planned_in(live, *campfire_cell).get(campfire_cell) == "Campfire", f"planned at {campfire_cell}: {planned_in(live, *campfire_cell)}")

    run_game.require_success(live.call_tool(SPAWN_THING_TOOL, {"defName": "PowerConduit", "x": conduit_cell[0], "z": conduit_cell[1]}), f"spawning a conduit at {conduit_cell}")
    set_unlimited_power(live, True)
    try:
        result = place_heater_by_mind(live, watched, heater_cell)
    finally:
        set_unlimited_power(live, False)
    record.expect("with a powered conduit near, the colonist gets an electric heater", result.startswith("Done") and "heater" in result and "power" in result, f"{watched}: {result}")
    record.expect("the game holds the heater blueprint", planned_in(live, *heater_cell).get(heater_cell) == "Heater", f"planned at {heater_cell}: {planned_in(live, *heater_cell)}")

    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": True}), "turning god mode on")
    bench_x, bench_z = place_near(live, TAILORING_BENCH_DESIGNATOR, {"x": door[0] - 8, "z": door[1]}, stuff="WoodLog")[0]
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": False}), "turning god mode off")
    parkas = {"recipe": "make parka", "bench": "hand tailor bench", "keep": 3}
    result = result_of_mind_action(live, watched, "add_bill", parkas, bill_line(parkas))
    record.expect("the colonist's parka bill is added and counts the parkas colonists wear", result.startswith("Done") and "make parka" in result and "keep 3" in result and "colonists wear" in result, f"{watched}: {result}")
    held = bills_at(live, bench_x, bench_z)
    record.expect("the bench holds the bill, kept until the colony has 3", [(bill.get("repeatMode"), bill.get("count")) for bill in held] == [("untilYouHave", 3)], f"bills at the bench: {held}")
    live.save(HEAT_CHECK_SAVE)
    saved = saved_bills_for(HEAT_CHECK_SAVE, PARKA_RECIPE)
    record.expect(
        "the saved parka bill counts the parkas colonists wear",
        [(bill.findtext("targetCount"), bill.findtext("includeEquipped")) for bill in saved] == [("3", "True")],
        f"saved parka bills: {[(bill.findtext('targetCount'), bill.findtext('includeEquipped')) for bill in saved]}",
    )


def state_after_the_next_write(live):
    run_game.require_success(live.call_tool(STEP_TICKS_TOOL, {"ticks": TICKS_BETWEEN_STATE_WRITES}), "letting the mod write the state file")
    return live.state()


def check_goal_state(live, record):
    """The state file the runner judges release goals by: scripts/scenarios.py saves a fresh start; a hut with a bed counts as a roofed bedroom only once it has a roof; a meal bill at a stove counts; each colonist's hunger reads as the game's own category; and a colonist killed with the debug tool shows among the deaths with the cause other."""
    made = scenarios.make_start_save(live.call_tool, GOAL_STATE_START_SAVE)
    colonists = live.colonists()
    record.expect(
        "scenarios.py saves a fresh start with its colonists",
        os.path.exists(os.path.join(SAVES_FOLDER, GOAL_STATE_START_SAVE + ".rws")) and sorted(made["colonists"]) == sorted(colonists),
        f"{made}",
    )
    corner, _, _ = scenarios.spawn_hut(live.call_tool, colonists)
    center = (corner[0] + 2, corner[1] + 2)
    run_game.require_success(live.call_tool(SPAWN_THING_TOOL, {"defName": "Bed", "x": center[0], "z": center[1]}), "spawning a bed in the hut")
    state = state_after_the_next_write(live)
    record.expect("a hut with a bed and no roof is no roofed bedroom", state.get("roofedBedrooms") == 0, f"roofedBedrooms: {state.get('roofedBedrooms')}")

    roof_over(live, (corner[0] + 1, corner[1] + 1), (corner[0] + 3, corner[1] + 3))
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": True}), "turning god mode on")
    stove_x, stove_z = place_near(live, STOVE_DESIGNATOR, {"x": corner[0] - 8, "z": corner[1]})[0]
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": False}), "turning god mode off")
    run_game.require_success(live.call_tool(ADD_BILL_TOOL, {"x": stove_x, "z": stove_z, "recipe": "CookMealSimple", "repeatMode": "count", "count": 5}), "adding a meal bill")
    victim = sorted(colonists)[-1]
    position = live.colonists()[victim]["position"]
    run_game.require_success(live.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": KILL, "x": position["x"], "z": position["z"]}), f"killing {victim}")
    state = state_after_the_next_write(live)
    record.expect("the roofed hut with a bed counts as a roofed bedroom", state.get("roofedBedrooms") == 1, f"roofedBedrooms: {state.get('roofedBedrooms')}")
    record.expect("the meal bill at the stove counts", state.get("mealBills") == 1, f"mealBills: {state.get('mealBills')}")
    hungers = {condition["name"]: condition.get("hunger") for condition in state.get("colonists", [])}
    record.expect(
        "each living colonist's hunger reads as the game's own category",
        set(hungers) == set(colonists) - {victim} and all(hunger in HUNGER_CATEGORIES for hunger in hungers.values()),
        f"{hungers}",
    )
    record.expect("the killed colonist shows among the deaths with the cause other", state.get("deaths") == [{"name": victim, "cause": "other"}], f"deaths: {state.get('deaths')}")


def letters_in_the_stack(live):
    return live.call_tool(LIST_LETTERS_TOOL, {"limit": 100}).get("letters", [])


def research_finished_letter(live, project):
    wanted = f"research finished: {project}".lower()
    return next((letter for letter in letters_in_the_stack(live) if letter.get("label", "").lower() == wanted), None)


def research_dialog_text(live):
    return " ".join(
        element.get("label") or ""
        for surface in game.fetch_ui_surfaces(live.call_tool)
        if surface.get("type") == RESEARCH_DIALOG_TYPE
        for element in surface.get("elements", [])
    )


def play_leaving_windows_open_until(live, done, most_chunks, speed="Normal", chunk_ms=PLAY_CHUNK_MS):
    """Like LiveGame.play_until, but leave every window RimWorld opens alone, so the check sees whether one pauses the game. A run that a pausing window cut short counts as played."""
    for _ in range(most_chunks):
        reply = live.call_tool(game.PLAY_FOR_TOOL, {"durationMs": chunk_ms, "speed": speed})
        if not run_game.pausing_windows(live.call_tool):
            run_game.require_success(reply, "playing")
        live.read_new_decisions()
        if done():
            return True
    return done()


def current_tick(live):
    return run_game.game_tick(live.call_tool(game.LIST_COLONISTS_TOOL, {}))


def set_fast_research(live, enabled):
    run_game.require_success(live.call_tool(SET_DEBUG_SETTING_TOOL, {"path": FAST_RESEARCH, "enabled": enabled}), f"turning fast research {'on' if enabled else 'off'}")


def keep_only_research(live, researcher):
    pawn = live.call_tool(PAWN_STATUS_TOOL, {"pawn": researcher})["pawns"][0]
    for work_type in set(pawn.get("workPriorities", {})) - set(pawn.get("incapableWork", [])):
        priority = 1 if work_type == "Research" else 0
        run_game.require_success(
            live.call_tool(SET_WORK_PRIORITY_TOOL, {"pawn": researcher, "workType": work_type, "priority": priority}), f"setting {work_type} to {priority} for {researcher}"
        )


def start_the_cheapest_project(live, researcher):
    """Have the researcher's mind start the cheapest project their next prompt lists as able to start now, and return its label."""
    asked_before = len(live.fake.prompts)
    live.play_until(lambda: live.fake.prompts_from(researcher, since_request=asked_before), most_chunks=4)
    prompts = live.fake.prompts_from(researcher, since_request=asked_before)
    projects = open_projects(prompt_section(prompts[-1] if prompts else "", RESEARCH_HEADING))
    if not projects:
        raise SystemExit(f"STOPPED: {researcher}'s prompt lists no research project that can start now")
    project = projects[0][0]
    result = result_of_mind_action(live, researcher, "start_research", {"project": project}, f"start_research {project}")
    if not result.startswith("Done"):
        raise SystemExit(f"STOPPED: {researcher} could not start {project}: {result}")
    return project


def finish_research_while_the_minds_play(live, record, researcher):
    project = start_the_cheapest_project(live, researcher)
    set_fast_research(live, True)
    play_leaving_windows_open_until(live, lambda: research_finished_letter(live, project) or run_game.pausing_windows(live.call_tool), MOST_CHUNKS_UNTIL_RESEARCH_FINISHES)
    set_fast_research(live, False)
    letter = research_finished_letter(live, project)
    labels = ", ".join(other.get("label", "") for other in letters_in_the_stack(live)) or "none"
    record.expect("a project the researcher finishes while the minds play arrives as a letter", letter is not None, f"{project}: " + (letter["label"] if letter else f"no letter; letters: {labels}"))
    windows = run_game.pausing_window_names(live.call_tool)
    record.expect("no window pauses the game when the project finishes", windows == "none", f"pausing windows: {windows}")
    tick = current_tick(live)
    play_leaving_windows_open_until(live, lambda: current_tick(live) > tick, most_chunks=1)
    record.expect("time keeps passing after the project finishes", current_tick(live) > tick, f"tick {tick}, then {current_tick(live)}")


def finish_research_with_the_minds_off(live, record, researcher):
    project = start_the_cheapest_project(live, researcher)
    live.set_minds(False)
    set_fast_research(live, True)
    play_leaving_windows_open_until(live, lambda: run_game.pausing_windows(live.call_tool), MOST_CHUNKS_UNTIL_RESEARCH_FINISHES)
    set_fast_research(live, False)
    dialog = research_dialog_text(live)
    record.expect(
        "with the minds off, RimWorld still opens its research dialog",
        f"research finished: {project}" in dialog.lower(),
        dialog or f"no dialog; pausing windows: {run_game.pausing_window_names(live.call_tool)}",
    )
    if dialog:
        run_game.require_success(live.call_tool(run_game.CLOSE_WINDOW_TOOL, {"windowType": RESEARCH_DIALOG_TYPE}), "closing the research dialog")
    live.set_minds(True)


def let_a_joiner_letter_expire_while_the_minds_play(live, record):
    run_game.require_success(live.call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": WANDERER_JOINS}), "sending a wanderer who asks to join")
    letter = next((other for other in letters_in_the_stack(live) if other.get("letterDef") == JOINER_LETTER_DEF), None)
    if letter is None:
        raise SystemExit("STOPPED: the wanderer quest sent no letter asking to join")
    deadline = letter["arrivalTick"] + TICKS_A_JOINER_LETTER_WAITS

    def still_in_the_stack():
        return any(other["id"] == letter["id"] for other in letters_in_the_stack(live))

    play_leaving_windows_open_until(
        live,
        lambda: run_game.pausing_windows(live.call_tool) or not still_in_the_stack(),
        MOST_SUPERFAST_CHUNKS_UNTIL_A_LETTER_EXPIRES,
        speed="Superfast",
        chunk_ms=game.LONGEST_SUPERFAST_RUN_MS,
    )
    windows = run_game.pausing_window_names(live.call_tool)
    tick = current_tick(live)
    left = still_in_the_stack()
    record.expect(
        "a wanderer's letter that waits for an answer expires unanswered at its deadline, and no window pauses the game",
        windows == "none" and not left and tick >= deadline,
        f"{letter['label']}: tick {tick}, deadline {deadline}, still in the stack: {left}, pausing windows: {windows}",
    )


def check_no_pause_for_the_player(live, record):
    """While the minds play, a research project a colonist finishes arrives as a letter, and a wanderer's letter with a deadline expires unanswered; neither opens a window that pauses the game. With the minds off, RimWorld still opens its research dialog. One researcher works only at a research bench placed with god mode, and fast research finishes a project in one stretch there."""
    live.new_colony()
    colonists = live.colonists()
    researcher = next(name for name in sorted(colonists) if "Research" not in live.call_tool(PAWN_STATUS_TOOL, {"pawn": name})["pawns"][0].get("incapableWork", []))
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": True}), "turning god mode on")
    place_near(live, RESEARCH_BENCH_DESIGNATOR, colonists[researcher]["position"], stuff="WoodLog")
    run_game.require_success(live.call_tool(GOD_MODE_TOOL, {"enabled": False}), "turning god mode off")
    live.set_minds(True)
    run_game.require_success(live.call_tool(STEP_TICKS_TOOL, {"ticks": TICKS_UNTIL_MINDS_SEED_PRIORITIES}), "letting the minds seed work priorities")
    keep_only_research(live, researcher)
    turn_off_work(live, [name for name in colonists if name != researcher], ["Research"])
    try:
        finish_research_while_the_minds_play(live, record, researcher)
        finish_research_with_the_minds_off(live, record, researcher)
    finally:
        set_fast_research(live, False)
    let_a_joiner_letter_expire_while_the_minds_play(live, record)


CHECKS: dict[str, Callable[[LiveGame, CheckRecord], None]] = {
    "add-bill": check_add_bill,
    "attack": check_attack,
    "build": check_build,
    "colony-needs": check_colony_needs,
    "colony-view": check_colony_view,
    "fight-fire": check_fight_fire,
    "fire-near-the-colony": check_fire_near_the_colony,
    "flee-a-melee-fight": check_flee_a_melee_fight,
    "goal-state": check_goal_state,
    "heat-and-clothing": check_heat_and_clothing,
    "idle-colonist": check_idle_colonist,
    "mind-panel": check_mind_panel,
    "minds-leave": check_minds_leave,
    "no-pause-for-the-player": check_no_pause_for_the_player,
    "place-zone": check_place_zone,
    "player-orders": check_player_orders,
    "rescue-and-tend": check_rescue_and_tend,
    "saved-scenarios": check_saved_scenarios,
    "seasonal-needs": check_seasonal_needs,
    "set-schedule": check_set_schedule,
    "set-work-priority": check_set_work_priority,
    "settling-needs": check_settling_needs,
    "shared-projects": check_shared_projects,
    "smoke": check_smoke,
    "start-research": check_start_research,
    "stale-replies": check_stale_replies,
    "stop-per-save": check_stop_per_save,
    "take-cover-and-retreat": check_take_cover_and_retreat,
}


def build():
    finished = subprocess.run([BUILD_SCRIPT_PATH], capture_output=True, text=True)
    if finished.returncode != 0:
        print((finished.stdout + finished.stderr)[-4000:])
        raise SystemExit("STOPPED: the build or a test failed, so no live check ran")
    return "build.sh passed"


def write_verdict(check_name, verdict):
    os.makedirs(VERDICTS_FOLDER, exist_ok=True)
    path = os.path.join(VERDICTS_FOLDER, f"{check_name}-{time.strftime('%Y%m%d-%H%M%S')}.json")
    with open(path, "w") as verdict_file:
        json.dump(verdict, verdict_file, indent=2)
    return path


def run_check(check_name, profile, skip_build):
    setup = [] if skip_build else [build()]
    setup.append(run_game_on_current_build(profile))
    call_tool = game.call_game_tool_json
    original_settings = run_game.all_setting_values(call_tool(run_game.GET_MOD_SETTINGS_TOOL, {"modId": run_game.MOD_ID}))
    fake = FakeModel().start()
    with open(MODEL_OVERRIDE_PATH, "w") as override_file:
        override_file.write(fake.model_file_text())
    record = CheckRecord()
    live = LiveGame(call_tool, fake)
    stopped_because = None
    try:
        CHECKS[check_name](live, record)
    except SystemExit as stop:
        stopped_because = str(stop)
        record.expect("the check ran to its end", False, stopped_because)
    finally:
        os.remove(MODEL_OVERRIDE_PATH)
        run_game.set_mod_switches(
            call_tool,
            original_settings.get(run_game.PAWN_MINDS_SETTING) is True,
            original_settings.get(run_game.CALL_CAP_SETTING),
        )
        call_tool(run_game.PAUSE_TOOL, {})
        fake.stop()
    errors = mod_errors(live.log_entries_since_start())
    record.expect("no mod errors in the game log", not errors, f"{len(errors)} errors" + (f", first: {errors[0][:300]}" if errors else ""))
    changes = run_game.git_output("status", "--porcelain")
    verdict = {
        "check": check_name,
        "passed": record.passed,
        "steps": [step.__dict__ for step in record.steps],
        "setup": setup,
        "fakeModelRequests": fake.requests_received,
        "decisions": len(live.decisions),
        "revision": run_game.git_output("rev-parse", "HEAD"),
        "uncommittedChanges": None if changes is None else changes != "",
    }
    path = write_verdict(check_name, verdict)
    print(("PASSED" if record.passed else "FAILED") + f": {check_name}, verdict in {path}", flush=True)
    return record.passed


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("check", nargs="?", choices=sorted(CHECKS), help="the check to run; leave out to list them")
    parser.add_argument("--visible", action="store_true", help="start RimWorld in a window you can watch instead of hidden")
    parser.add_argument("--no-build", action="store_true", help="skip build.sh, for a re-run with no code change")
    arguments = parser.parse_args()
    if arguments.check is None:
        for name, check in sorted(CHECKS.items()):
            print(f"{name}: {check.__doc__}")
        return
    passed = run_check(arguments.check, "visible" if arguments.visible else "hidden", arguments.no_build)
    sys.exit(0 if passed else 1)


if __name__ == "__main__":
    main()
