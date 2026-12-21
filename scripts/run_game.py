import argparse
import json
import os
import re
import subprocess
import sys
import time
from dataclasses import dataclass, replace
from enum import Enum

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import game

TICKS_PER_DAY = 60000
TICKS_PER_HOUR = 2500
MOD_ID = "mod-settings:connor.colonyagents:66032c084008d6f8"
PAWN_MINDS_SETTING = "PawnMindsPlay"
CALL_CAP_SETTING = "MostCallsPerDay"
DEFAULT_CALL_CAP = 250
SPEEDS = ("Normal", "Fast", "Superfast")
LONGEST_CHUNK_MS = game.LONGEST_RUN_MS
LONGEST_SUPERFAST_CHUNK_MS = game.LONGEST_SUPERFAST_RUN_MS
CHUNKS_WITHOUT_TIME_BEFORE_STOP = 3
SECONDS_TO_WAIT_FOR_COLONIST_AFTER_LOAD = 60
SECONDS_TO_WAIT_FOR_STATE_FILE_AFTER_LOAD = 60
COLONY_AGENTS_FOLDER = os.path.join(os.path.expanduser("~"), "colony-agents", "data")
MODEL_SETTINGS_PATH = os.path.join(os.path.expanduser("~"), ".colony-agents.conf")
STATE_FILE_PATH = os.path.join(COLONY_AGENTS_FOLDER, "state.json")
PLAYER_LOG_PATH = os.path.join(
    os.path.expanduser("~"), "Library", "Application Support", "Ludeon Studios", "RimWorld by Ludeon Studios", "Logs", "Player.log"
)
GAME_ERROR_LINE = re.compile(r"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d+\s+ERROR \[[^\]]*\] (.*)$")

GET_MOD_SETTINGS_TOOL = "rimworld_rimworld_get_mod_settings"
UPDATE_MOD_SETTINGS_TOOL = "rimworld_rimworld_update_mod_settings"
MAP_SUMMARY_TOOL = "rimworld_rimworld_get_map_summary"
LIST_BUILDINGS_TOOL = "rimworld_rimworld_list_buildings"
SAVE_TOOL = "rimworld_rimworld_save_game"
PAUSE_TOOL = "rimworld_rimworld_pause_game"
CELLS_INFO_TOOL = "rimworld_rimworld_get_cells_info"
UI_STATE_TOOL = "rimworld_rimworld_get_ui_state"
CLOSE_WINDOW_TOOL = "rimworld_rimworld_close_window"
CLICK_UI_TARGET_TOOL = "rimworld_rimworld_click_ui_target"
SET_TIME_SPEED_TOOL = "rimworld_rimworld_set_time_speed"
EXECUTE_DEBUG_ACTION_TOOL = "rimworld_rimworld_execute_debug_action"
PREFS_PATH = os.path.join(os.path.expanduser("~"), "Library", "Application Support", "RimWorld", "Config", "Prefs.xml")
AUTOMATIC_PAUSE_OFF = "<automaticPauseMode>Never</automaticPauseMode>"
READ_TOOLS = frozenset(
    {
        game.LIST_COLONISTS_TOOL,
        game.PAWN_STATUS_TOOL,
        GET_MOD_SETTINGS_TOOL,
        UI_STATE_TOOL,
        MAP_SUMMARY_TOOL,
        LIST_BUILDINGS_TOOL,
        CELLS_INFO_TOOL,
    }
)
TOOLS_ALLOWED_IN_A_HANDS_OFF_RUN = READ_TOOLS | {SAVE_TOOL}
NAMING_DIALOG_TYPE = "RimWorld.Dialog_NamePlayerFactionAndSettlement"
NAMING_OPTIONS_DEBUG_ACTION = "Actions\\Show more actions\\Name settlement..."
DEBUG_OPTIONS_WINDOW_TYPE = "LudeonTK.Dialog_DebugOptionListLister"
NAME_FACTION_AND_SETTLEMENT_OPTION = "Faction and faction base"
MOST_WINDOWS_DISMISSED_BEFORE_A_CHUNK = 5
STALL_FLAGS = ("automationReady", "visualReady", "longEventPending", "playable", "paused")


class StopKind(Enum):
    NO_GAME = "no_game"
    ALL_DEAD = "all_dead"
    SCENARIO_HANDLED = "scenario_handled"
    SCENARIO_TIME_LIMIT = "scenario_time_limit"
    DAY_LIMIT = "day_limit"
    CALL_CAP = "call_cap"
    PAWN_MINDS_STOPPED = "pawn_minds_stopped"
    TIME_STOPPED = "time_stopped"


class Scenario(Enum):
    RAID = "raid"
    FIRE = "fire"


SCENARIO_HOURS = {Scenario.RAID: 24, Scenario.FIRE: 3}


class Goal(Enum):
    STAY_ALIVE_AND_FED = "stay-alive-and-fed"
    FEED_THE_COLONY = "feed-the-colony"
    SETTLE_IN = "settle-in"
    SURVIVE_THE_YEAR = "survive-the-year"


GOAL_HELP = {
    Goal.STAY_ALIVE_AND_FED: "every starting colonist lives and the colony holds at least 6 usable meals",
    Goal.FEED_THE_COLONY: "nobody dies, nobody stays urgently hungry or starving for more than 3 in-game hours, the colony holds a usable meal, and a mind changed a work priority or a schedule",
    Goal.SETTLE_IN: "the colony has a roofed bedroom, a crop sown in a growing zone, and a meal bill at a cooking bench",
    Goal.SURVIVE_THE_YEAR: "no colonist dies of the cold or of hunger",
}
GOAL_STATE_KEYS = {
    Goal.STAY_ALIVE_AND_FED: (),
    Goal.FEED_THE_COLONY: ("colonists",),
    Goal.SETTLE_IN: ("roofedBedrooms", "cropsSown", "mealBills"),
    Goal.SURVIVE_THE_YEAR: ("deaths",),
}
MOST_HOURS_URGENTLY_HUNGRY = 3
URGENT_HUNGER = ("UrgentlyHungry", "Starving")
WORK_CHANGES = ("set_work_priority", "set_schedule")
DEATHS_THE_YEAR_FORBIDS = {"cold": "the cold", "hunger": "hunger"}


@dataclass(frozen=True)
class Stop:
    kind: StopKind
    because: str


@dataclass
class RunPlan:
    run_id: str
    save_name: str
    pawn_minds_on: bool
    days: int
    speed: str
    call_cap: int | None
    hands_off: bool
    scenario: Scenario | None = None
    goal: Goal = Goal.STAY_ALIVE_AND_FED


@dataclass(frozen=True)
class RunPaths:
    run_folder: str
    minds_log: str
    state_file: str
    game_log: str
    model_settings: str
    prefs: str


@dataclass(frozen=True)
class RunStart:
    starting_names: list[str]
    last_day: int
    call_cap: int
    scenario_ends_at_tick: int | None = None


@dataclass
class Check:
    colonists_reply: dict
    pawn_status_reply: dict
    settings_reply: dict
    colony_state: dict
    records: list[dict]
    recent_ticks: list[int]

    @property
    def tick(self):
        return game_tick(self.colonists_reply)


def run_paths(run_id):
    return RunPaths(
        run_folder=os.path.join(COLONY_AGENTS_FOLDER, "runs", run_id),
        minds_log=os.path.join(COLONY_AGENTS_FOLDER, "minds.jsonl"),
        state_file=STATE_FILE_PATH,
        game_log=PLAYER_LOG_PATH,
        model_settings=MODEL_SETTINGS_PATH,
        prefs=PREFS_PATH,
    )


def day_number(tick):
    return tick // TICKS_PER_DAY + 1


def parse_log_text(text):
    *complete_lines, leftover = text.split("\n")
    records = [json.loads(line) for line in complete_lines if line.strip()]
    return records, leftover


def log_size(log_path):
    return os.path.getsize(log_path) if os.path.exists(log_path) else 0


def read_new_log_records(log_path, offset):
    if not os.path.exists(log_path):
        return [], offset
    with open(log_path, "rb") as log_file:
        log_file.seek(offset)
        text = log_file.read().decode("utf-8")
    records, leftover = parse_log_text(text)
    return records, offset + len(text.encode("utf-8")) - len(leftover.encode("utf-8"))


def read_new_game_errors(game_log_path, offset):
    if not os.path.exists(game_log_path):
        return [], 0
    if os.path.getsize(game_log_path) < offset:
        offset = 0
    with open(game_log_path, "rb") as game_log_file:
        game_log_file.seek(offset)
        text = game_log_file.read().decode("utf-8", errors="replace")
    *complete_lines, leftover = text.split("\n")
    errors = []
    for line in complete_lines:
        found = GAME_ERROR_LINE.match(line)
        if found:
            errors.append(found.group(1))
    return errors, offset + len(text.encode("utf-8")) - len(leftover.encode("utf-8"))


def game_errors_line(errors):
    return {"gameErrors": len(errors), "firstGameError": errors[0] if errors else None}


def keep_run_mind_lines(run_folder, records):
    with open(os.path.join(run_folder, "minds.jsonl"), "a") as run_minds_file:
        for record in records:
            run_minds_file.write(json.dumps({"day": day_number(record.get("tick", 0)), **record}) + "\n")


def model_usage_for_day(records, day):
    records_of_day = [
        record for record in records if day_number(record.get("tick", 0)) == day
    ]
    return {
        "modelCalls": len(records_of_day),
        "promptTokens": sum(record.get("promptTokens", 0) for record in records_of_day),
        "completionTokens": sum(record.get("completionTokens", 0) for record in records_of_day),
        "errors": sum(1 for record in records_of_day if record.get("error")),
    }


def game_tick(colonists_reply):
    return colonists_reply.get("state", {}).get("tick", 0)


def setting_value(settings_reply, name):
    for child in settings_reply.get("root", {}).get("children", []):
        if child.get("name") == name:
            return child.get("value")
    return None


def describe_wound(hediff):
    if hediff.get("part"):
        return f"{hediff['label']} ({hediff['part']})"
    return hediff["label"]


def colonist_score(pawn):
    return {
        "name": pawn.get("name"),
        "food": pawn.get("needs", {}).get("Food"),
        "mood": pawn.get("moodPercent"),
        "downed": pawn.get("downed"),
        "pain": pawn.get("pain"),
        "bleedRatePerDay": pawn.get("bleedRatePerDay"),
        "wounds": [describe_wound(hediff) for hediff in pawn.get("hediffs", [])],
    }


def building_counts(building_replies):
    counts = {}
    for reply in building_replies:
        for building in reply.get("buildings", []):
            counts[building["defName"]] = counts.get(building["defName"], 0) + 1
    return dict(sorted(counts.items()))


def stocked_items_wealth(map_summary_reply):
    items = map_summary_reply.get("wealth", {}).get("items")
    return round(items) if items is not None else None


def read_state_file(state_path):
    if not os.path.exists(state_path):
        return {}
    with open(state_path) as state_file:
        return json.load(state_file)


def farm_counts(colony_state):
    return {key: colony_state[key] for key in ("growingCells", "cropsSown") if key in colony_state}


def scorecard_line(day, check, map_summary_reply, building_replies, stop):
    return {
        "day": day,
        "tick": check.tick,
        "alive": not every_colonist_died(check.colonists_reply),
        "livingColonists": len(game.living_colonist_names(check.colonists_reply)),
        "colonists": [colonist_score(pawn) for pawn in check.pawn_status_reply.get("pawns", [])],
        "usableMeals": check.colony_state.get("usableMeals"),
        "stockedItemsWealth": stocked_items_wealth(map_summary_reply),
        "buildings": building_counts(building_replies),
        **model_usage_for_day(check.records, day),
        "stopKind": stop.kind.value if stop else None,
        "stoppedBecause": stop.because if stop else None,
        **farm_counts(check.colony_state),
    }


def every_colonist_died(colonists_reply):
    return not game.living_colonist_names(colonists_reply)


def day_limit_passed(tick, last_day):
    return day_number(tick) > last_day


def calls_allowed_for_colony(call_cap, colonist_count):
    return call_cap * max(1, colonist_count)


def call_cap_reached(records, day, call_cap, colonist_count):
    return model_usage_for_day(records, day)["modelCalls"] >= calls_allowed_for_colony(call_cap, colonist_count)


def switch_turned_off(settings_reply, setting, wanted_on):
    return wanted_on and setting_value(settings_reply, setting) is not True


def time_stopped(recent_ticks):
    last_ticks = recent_ticks[-(CHUNKS_WITHOUT_TIME_BEFORE_STOP + 1):]
    return len(last_ticks) > CHUNKS_WITHOUT_TIME_BEFORE_STOP and len(set(last_ticks)) == 1


LEAST_USABLE_MEALS_TO_PASS = 6


def gate_failures(starting_names, living_names, usable_meals, stopped_early_because):
    failures = []
    if stopped_early_because:
        failures.append(f"the run stopped before the last day ended: {stopped_early_because}")
    for name in starting_names:
        if name not in living_names:
            failures.append(f"{name} is not among the living colonists")
    if usable_meals is None:
        failures.append(f"no meal count: the state file {STATE_FILE_PATH} is missing or comes from an older mod build")
    elif usable_meals < LEAST_USABLE_MEALS_TO_PASS:
        failures.append(f"the colony holds {usable_meals} usable meals and needs at least {LEAST_USABLE_MEALS_TO_PASS}")
    return failures


def hunger_sample(colony_state):
    return {condition["name"]: condition.get("hunger", "") for condition in colony_state.get("colonists", [])}


def longest_urgent_hunger_ticks(samples):
    """For each colonist, the longest stretch in ticks from a sample that finds them urgently hungry or starving to the last sample in a row that still does."""
    longest, since = {}, {}
    for tick, hungers in samples:
        for name in list(since):
            if hungers.get(name) not in URGENT_HUNGER:
                del since[name]
        for name, hunger in hungers.items():
            if hunger in URGENT_HUNGER:
                since.setdefault(name, tick)
                longest[name] = max(longest.get(name, 0), tick - since[name])
    return longest


def work_changes_by_minds(records):
    return [record for record in records if record.get("action", "").split(" ")[0] in WORK_CHANGES and record.get("result", "").startswith("Done")]


def missing_state_failures(goal, colony_state):
    missing = [key for key in GOAL_STATE_KEYS[goal] if key not in colony_state]
    if goal is Goal.FEED_THE_COLONY and any("hunger" not in condition for condition in colony_state.get("colonists", [])):
        missing.append("colonists' hunger")
    return [f"the state file {STATE_FILE_PATH} lacks {', '.join(missing)}, so the game ran an older mod build"] if missing else []


def goal_failures(goal, starting_names, living_names, colony_state, usable_meals, records, hunger_samples, stopped_early_because):
    if goal is Goal.STAY_ALIVE_AND_FED:
        return gate_failures(starting_names, living_names, usable_meals, stopped_early_because)
    failures = [f"the run stopped before the last day ended: {stopped_early_because}"] if stopped_early_because else []
    failures += missing_state_failures(goal, colony_state)
    if goal is Goal.FEED_THE_COLONY:
        failures += [f"{name} is not among the living colonists" for name in starting_names if name not in living_names]
        failures += [
            f"{name} stayed urgently hungry or starving for {ticks / TICKS_PER_HOUR:.1f} in-game hours, more than {MOST_HOURS_URGENTLY_HUNGRY}"
            for name, ticks in sorted(longest_urgent_hunger_ticks(hunger_samples).items())
            if ticks > MOST_HOURS_URGENTLY_HUNGRY * TICKS_PER_HOUR
        ]
        if usable_meals is not None and usable_meals <= 0:
            failures.append("the colony holds no usable meals")
        if not work_changes_by_minds(records):
            failures.append("no mind changed a work priority or a schedule")
    if goal is Goal.SETTLE_IN:
        if colony_state.get("roofedBedrooms") == 0:
            failures.append("the colony has no roofed bedroom")
        if colony_state.get("cropsSown") == 0:
            failures.append("no crop is sown in a growing zone")
        if colony_state.get("mealBills") == 0:
            failures.append("no cooking bench holds a meal bill")
    if goal is Goal.SURVIVE_THE_YEAR:
        failures += [f"{death['name']} died of {DEATHS_THE_YEAR_FORBIDS[death['cause']]}" for death in colony_state.get("deaths", []) if death["cause"] in DEATHS_THE_YEAR_FORBIDS]
    return failures


def plural(count, singular, plural_form):
    return f"{count} {singular if count == 1 else plural_form}"


def threat_missing_at_start(scenario, colony_state):
    if scenario is Scenario.RAID and not colony_state["activeThreats"]:
        return "no hostile threatens the colony, so the save holds no raid"
    if scenario is Scenario.FIRE and not colony_state["burningCells"]:
        return "no fire burns on the home map, so the save holds no fire"
    return None


def scenario_failures(starting_names, colony_state):
    failures = []
    if colony_state["activeThreats"]:
        failures.append(plural(colony_state["activeThreats"], "hostile still threatens", "hostiles still threaten") + " the colony")
    if colony_state["burningCells"]:
        failures.append(plural(colony_state["burningCells"], "cell still burns", "cells still burn"))
    conditions = {condition["name"]: condition for condition in colony_state["colonists"]}
    for name in starting_names:
        condition = conditions.get(name)
        if condition is None:
            failures.append(f"{name} is not among the colonists on the home map")
            continue
        if condition["untendedWounds"]:
            failures.append(f"{name} has " + plural(condition["untendedWounds"], "untended wound", "untended wounds"))
        if condition["downed"]:
            failures.append(f"{name} is downed")
        if condition["drafted"]:
            failures.append(f"{name} is still drafted")
        if condition["mentalState"]:
            failures.append(f"{name} is in a mental state: {condition['mentalState']}")
    return failures


def scenario_verdict_failures(stop, starting_names, colony_state):
    if stop.kind is StopKind.SCENARIO_HANDLED:
        return []
    return [f"the run stopped before the scenario was handled: {stop.because}"] + scenario_failures(starting_names, colony_state)


def intervention_failures(interventions):
    return [
        f"the runner tried to send {intervention['tool']} on day {intervention['day']} in a hands-off run"
        for intervention in interventions
    ]


def write_verdict(run_folder, verdict):
    with open(os.path.join(run_folder, "verdict.json"), "w") as verdict_file:
        json.dump(verdict, verdict_file)
    failures = verdict["failures"]
    print("FAIL: " + "; ".join(failures) if failures else "PASS", flush=True)


def guard_after_setup(call_tool, plan, day, interventions):
    def call_tool_after_setup(tool, arguments):
        if not plan.hands_off or tool in TOOLS_ALLOWED_IN_A_HANDS_OFF_RUN:
            return call_tool(tool, arguments)
        interventions.append({"tool": tool, "arguments": arguments, "day": day})
        return {"success": False, "message": f"REFUSED: a hands-off run sends no {tool} after setup"}

    return call_tool_after_setup


def stop_reason(plan, start, check):
    tick = check.tick
    day = day_number(tick)
    if not game.game_is_loaded(check.colonists_reply):
        return Stop(StopKind.NO_GAME, "no game is loaded")
    if every_colonist_died(check.colonists_reply):
        return Stop(StopKind.ALL_DEAD, "every colonist died")
    if plan.scenario and not scenario_failures(start.starting_names, check.colony_state):
        return Stop(StopKind.SCENARIO_HANDLED, f"the {plan.scenario.value} is handled: the threat is gone, nobody is left untended, and every colonist is back at work")
    if plan.scenario and tick >= start.scenario_ends_at_tick:
        return Stop(StopKind.SCENARIO_TIME_LIMIT, f"the {plan.scenario.value}'s time limit of {SCENARIO_HOURS[plan.scenario]} in-game hours passed")
    if day_limit_passed(tick, start.last_day):
        return Stop(StopKind.DAY_LIMIT, f"the day limit passed: day {start.last_day} was the last day")
    colonist_count = len(game.living_colonist_names(check.colonists_reply))
    if plan.pawn_minds_on and call_cap_reached(check.records, day, start.call_cap, colonist_count):
        total = calls_allowed_for_colony(start.call_cap, colonist_count)
        return Stop(
            StopKind.CALL_CAP,
            f"the call cap of {total} model calls on day {day} was reached ({start.call_cap} for each of {colonist_count} colonists)",
        )
    minds_stopped_because = check.colony_state.get("mindsStoppedBecause")
    if plan.pawn_minds_on and minds_stopped_because:
        return Stop(StopKind.PAWN_MINDS_STOPPED, f"the AI minds stopped in this game: {minds_stopped_because}")
    if switch_turned_off(check.settings_reply, PAWN_MINDS_SETTING, plan.pawn_minds_on):
        return Stop(StopKind.PAWN_MINDS_STOPPED, "the Let AI minds play the colonists setting was turned off during the run")
    if time_stopped(check.recent_ticks):
        return Stop(
            StopKind.TIME_STOPPED,
            f"time stopped passing: the tick stayed at {tick} for {CHUNKS_WITHOUT_TIME_BEFORE_STOP} runs, a window may be open",
        )
    return None


def chunk_length_ms(speed):
    if speed == "Superfast":
        return LONGEST_SUPERFAST_CHUNK_MS
    return LONGEST_CHUNK_MS


def stall_report(call_tool):
    state = call_tool(CELLS_INFO_TOOL, {"x": 0, "z": 0}).get("state", {})
    return ", ".join(f"{flag}={state.get(flag)}" for flag in STALL_FLAGS)


def require_success(reply, what):
    if not reply.get("success"):
        raise SystemExit(f"STOPPED: {what} failed: {reply.get('message') or reply}")
    return reply


def remove_state_file(state_path):
    if os.path.exists(state_path):
        os.remove(state_path)


def wait_for_state_file(state_path):
    for _ in range(SECONDS_TO_WAIT_FOR_STATE_FILE_AFTER_LOAD):
        state = read_state_file(state_path)
        if state:
            return state
        time.sleep(1)
    raise SystemExit(f"STOPPED: the loaded game wrote no state file to {state_path} within {SECONDS_TO_WAIT_FOR_STATE_FILE_AFTER_LOAD} seconds")


def require_threat_at_start(plan, state_path):
    state = wait_for_state_file(state_path)
    if "activeThreats" not in state:
        raise SystemExit(f"STOPPED: the state file {state_path} has no threat counts, so the mod build is older than this runner")
    missing = threat_missing_at_start(plan.scenario, state)
    if missing:
        raise SystemExit(f"STOPPED: {plan.save_name} cannot start the {plan.scenario.value} scenario: {missing}")


def load_save(call_tool, save_name):
    refusal = game.load_refusal_now(call_tool)
    if refusal:
        raise SystemExit(refusal)
    load_arguments = {"saveName": save_name, "readiness": "visual", "pauseIfNeeded": True}
    require_success(call_tool(game.LOAD_TOOL, load_arguments), f"loading {save_name}")
    game.use_up_load_permission()


def wait_for_colonist_then_pause(call_tool):
    for _ in range(SECONDS_TO_WAIT_FOR_COLONIST_AFTER_LOAD):
        if game.living_colonist_names(call_tool(game.LIST_COLONISTS_TOOL, {})):
            call_tool(PAUSE_TOOL, {})
            return
        time.sleep(1)
    raise SystemExit(f"STOPPED: no colonist appeared within {SECONDS_TO_WAIT_FOR_COLONIST_AFTER_LOAD} seconds of loading the save")


def set_mod_switches(call_tool, pawn_minds_on, call_cap):
    values = {PAWN_MINDS_SETTING: pawn_minds_on}
    if call_cap is not None:
        values[CALL_CAP_SETTING] = call_cap
    return require_success(
        call_tool(UPDATE_MOD_SETTINGS_TOOL, {"modId": MOD_ID, "values": values, "write": True}),
        "setting the Colony Agents switches",
    )


def all_setting_values(settings_reply):
    return {child.get("name"): child.get("value") for child in settings_reply.get("root", {}).get("children", [])}


def read_conf_values(path):
    settings = {}
    if os.path.exists(path):
        with open(path) as settings_file:
            for line in settings_file:
                key, separator, value = line.partition("=")
                if separator and key.strip():
                    settings[key.strip()] = value.strip()
    return settings


def read_model_settings(path):
    settings = read_conf_values(path)
    return {"model": settings.get("model"), "modelService": settings.get("baseUrl")}


def git_output(*words):
    finished = subprocess.run(["git", *words], cwd=game.PROJECT_FOLDER, capture_output=True, text=True)
    return finished.stdout.strip() if finished.returncode == 0 else None


def record_of_what_ran(plan, settings_reply, paths):
    changes = git_output("status", "--porcelain")
    return {
        "runId": plan.run_id,
        "save": plan.save_name,
        "pawnMinds": plan.pawn_minds_on,
        "days": plan.days,
        "speed": plan.speed,
        "handsOff": plan.hands_off,
        "scenario": plan.scenario.value if plan.scenario else None,
        "goal": None if plan.scenario else plan.goal.value,
        "modSettings": all_setting_values(settings_reply),
        **read_model_settings(paths.model_settings),
        "revision": git_output("rev-parse", "HEAD"),
        "uncommittedChanges": None if changes is None else changes != "",
    }


def button_target(call_tool, window_type, label):
    for surface in game.fetch_ui_surfaces(call_tool):
        if surface.get("type") != window_type:
            continue
        for element in surface.get("elements", []):
            if element.get("actionable") and (element.get("label") or "").strip() == label:
                return element["targetId"]
    return None


def press_button(call_tool, window_type, label):
    button = button_target(call_tool, window_type, label)
    if button is None:
        open_windows = ", ".join(window["type"] for window in call_tool(UI_STATE_TOOL, {}).get("windows", [])) or "none"
        raise SystemExit(f"STOPPED: setup found no {label} button in {window_type}; windows open: {open_windows}")
    require_success(call_tool(CLICK_UI_TARGET_TOOL, {"targetId": button}), f"pressing {label} in {window_type}")


def name_the_colony(call_tool):
    require_success(call_tool(EXECUTE_DEBUG_ACTION_TOOL, {"path": NAMING_OPTIONS_DEBUG_ACTION}), "opening RimWorld's naming options")
    press_button(call_tool, DEBUG_OPTIONS_WINDOW_TYPE, NAME_FACTION_AND_SETTLEMENT_OPTION)
    press_button(call_tool, NAMING_DIALOG_TYPE, "OK")
    if any(window["type"] == NAMING_DIALOG_TYPE for window in call_tool(UI_STATE_TOOL, {}).get("windows", [])):
        raise SystemExit("STOPPED: RimWorld kept its naming dialog open after OK, so it refused the names it suggested")
    print("named the faction and its settlement during setup, so RimWorld's naming dialog stays shut during the run", flush=True)


def button_that_dismisses(call_tool, window):
    if window.get("closeOnCancel") is False:
        return button_target(call_tool, window["type"], "Postpone")
    return None


def pausing_windows(call_tool):
    return [window for window in call_tool(UI_STATE_TOOL, {}).get("windows", []) if window.get("forcePause")]


def pausing_window_names(call_tool):
    return ", ".join(window["type"] for window in pausing_windows(call_tool)) or "none"


def dismiss_pausing_windows(call_tool):
    dismissed = []
    for _ in range(MOST_WINDOWS_DISMISSED_BEFORE_A_CHUNK):
        windows_open = pausing_windows(call_tool)
        if not windows_open:
            break
        window = windows_open[0]
        button = button_that_dismisses(call_tool, window)
        if button:
            call_tool(CLICK_UI_TARGET_TOOL, {"targetId": button})
        else:
            call_tool(CLOSE_WINDOW_TOOL, {"windowType": window["type"]})
        dismissed.append(window["type"])
    return dismissed


def play_one_chunk(call_tool, plan):
    for window_type in dismiss_pausing_windows(call_tool):
        print(f"closed the pausing window {window_type} before the next run", flush=True)
    arguments = {"durationMs": chunk_length_ms(plan.speed), "speed": plan.speed}
    refusal = game.long_run_refusal(game.PLAY_FOR_TOOL, arguments)
    if refusal:
        raise SystemExit(refusal)
    call_tool(game.PLAY_FOR_TOOL, arguments)


def wait_one_chunk(call_tool, plan):
    time.sleep(chunk_length_ms(plan.speed) / 1000)


def start_time(call_tool, plan):
    if plan.hands_off:
        call_tool(SET_TIME_SPEED_TOOL, {"speed": plan.speed})
        return wait_one_chunk
    return play_one_chunk


def read_all_buildings(call_tool):
    replies = []
    offset = 0
    while offset is not None:
        reply = call_tool(LIST_BUILDINGS_TOOL, {"playerOnly": True, "offset": offset})
        replies.append(reply)
        offset = reply.get("page", {}).get("nextOffset")
    return replies


def finish_day(call_tool, plan, run_folder, day, check, stop, game_errors):
    line = scorecard_line(day, check, call_tool(MAP_SUMMARY_TOOL, {}), read_all_buildings(call_tool), stop)
    line.update(game_errors_line(game_errors))
    save_name = f"run-{plan.run_id}-day-{day}"
    if plan.hands_off:
        line["outsideInput"] = [{"tool": SAVE_TOOL, "arguments": {"saveName": save_name}}]
    with open(os.path.join(run_folder, "days.jsonl"), "a") as days_file:
        days_file.write(json.dumps(line) + "\n")
    require_success(call_tool(SAVE_TOOL, {"saveName": save_name}), f"saving {save_name}")
    print(
        f"day {day}: {line['livingColonists']} colonists living, model calls {line['modelCalls']}, "
        f"tokens {line['promptTokens']}+{line['completionTokens']}, errors {line['errors']}, "
        f"game errors {line['gameErrors']}, saved {save_name}",
        flush=True,
    )
    return line


def require_no_automatic_pause(prefs_path):
    with open(prefs_path) as prefs_file:
        if AUTOMATIC_PAUSE_OFF in prefs_file.read():
            return
    raise SystemExit(
        f"STOPPED: RimWorld pauses itself when a threat letter arrives unless {prefs_path} holds {AUTOMATIC_PAUSE_OFF}, "
        "and a hands-off run sends no input to unpause it. Set Options, Gameplay, Automatic pause to Never, then start the run again."
    )


def run_game(call_tool, plan, paths):
    if os.path.exists(os.path.join(paths.run_folder, "days.jsonl")):
        raise SystemExit(f"STOPPED: {paths.run_folder} already holds a run. Pick another --id.")
    if plan.hands_off:
        require_no_automatic_pause(paths.prefs)
    remove_state_file(paths.state_file)
    load_save(call_tool, plan.save_name)
    wait_for_colonist_then_pause(call_tool)
    name_the_colony(call_tool)
    return play_loaded_game(call_tool, plan, paths)


def play_loaded_game(call_tool, plan, paths):
    os.makedirs(paths.run_folder, exist_ok=True)
    if plan.scenario:
        require_threat_at_start(plan, paths.state_file)
    settings_after_setup = set_mod_switches(call_tool, plan.pawn_minds_on, plan.call_cap)
    what_ran = record_of_what_ran(plan, settings_after_setup, paths)
    log_offset = log_size(paths.minds_log)
    records = []
    game_log_offset = log_size(paths.game_log)
    game_errors = []
    colonists_reply = call_tool(game.LIST_COLONISTS_TOOL, {})
    day = day_number(game_tick(colonists_reply))
    start = RunStart(
        starting_names=game.living_colonist_names(colonists_reply),
        last_day=day + plan.days - 1,
        call_cap=setting_value(settings_after_setup, CALL_CAP_SETTING) or DEFAULT_CALL_CAP,
        scenario_ends_at_tick=game_tick(colonists_reply) + SCENARIO_HOURS[plan.scenario] * TICKS_PER_HOUR if plan.scenario else None,
    )
    recent_ticks = [game_tick(colonists_reply)]
    hunger_samples = []
    let_time_pass = start_time(call_tool, plan)
    interventions = []
    while True:
        call_tool_after_setup = guard_after_setup(call_tool, plan, day, interventions)
        let_time_pass(call_tool_after_setup, plan)
        colonists_reply = call_tool_after_setup(game.LIST_COLONISTS_TOOL, {})
        pawn_status_reply = call_tool_after_setup(game.PAWN_STATUS_TOOL, {})
        settings_reply = call_tool_after_setup(GET_MOD_SETTINGS_TOOL, {"modId": MOD_ID})
        new_records, log_offset = read_new_log_records(paths.minds_log, log_offset)
        records.extend(new_records)
        keep_run_mind_lines(paths.run_folder, new_records)
        new_game_errors, game_log_offset = read_new_game_errors(paths.game_log, game_log_offset)
        game_errors.extend(new_game_errors)
        recent_ticks.append(game_tick(colonists_reply))
        check = Check(
            colonists_reply=colonists_reply,
            pawn_status_reply=pawn_status_reply,
            settings_reply=settings_reply,
            colony_state=read_state_file(paths.state_file),
            records=records,
            recent_ticks=recent_ticks,
        )
        hunger_samples.append((check.tick, hunger_sample(check.colony_state)))
        stop = stop_reason(plan, start, check)
        if stop and stop.kind is StopKind.TIME_STOPPED:
            pausing_windows_named = f"pausing windows: {pausing_window_names(call_tool_after_setup)}"
            game_flags = f"game flags: {stall_report(call_tool_after_setup)}"
            stop = replace(stop, because=f"{stop.because}; {pausing_windows_named}; {game_flags}")
        if day_number(check.tick) > day and not stop:
            finish_day(call_tool_after_setup, plan, paths.run_folder, day, check, None, game_errors)
            game_errors = []
        if stop:
            line = finish_day(call_tool_after_setup, plan, paths.run_folder, day, check, stop, game_errors)
            print("STOPPED: " + stop.because, flush=True)
            if plan.scenario:
                failures = scenario_verdict_failures(stop, start.starting_names, check.colony_state)
            else:
                stopped_early_because = None if day_limit_passed(check.tick, start.last_day) else stop.because
                living_names = game.living_colonist_names(check.colonists_reply)
                failures = goal_failures(plan.goal, start.starting_names, living_names, check.colony_state, line["usableMeals"], records, hunger_samples, stopped_early_because)
            failures += intervention_failures(interventions)
            verdict = {
                "passed": not failures,
                "failures": failures,
                "stopKind": stop.kind.value,
                "interventions": interventions,
                "run": what_ran,
            }
            write_verdict(paths.run_folder, verdict)
            return stop
        day = day_number(check.tick)


def parse_command_line(words):
    parser = argparse.ArgumentParser(
        description="Play a RimWorld save with no human input, score every in-game day and save the game each day."
    )
    parser.add_argument("--id", default=time.strftime("%Y%m%d-%H%M%S"), help="run name, used in the folder and save names")
    parser.add_argument("--save", default="starting-save-3", help="save to load first")
    parser.add_argument("--pawn-minds", choices=("on", "off"), default="off", help="whether AI minds play the colonists in this run")
    parser.add_argument("--days", type=int, default=5, help="how many in-game days to play")
    parser.add_argument("--speed", choices=SPEEDS, default="Normal")
    parser.add_argument("--call-cap", type=int, default=None, help="set the mod's most model calls per colonist per in-game day")
    parser.add_argument(
        "--scenario",
        choices=[scenario.value for scenario in Scenario],
        default=None,
        help="play a saved raid or fire scenario: the save must start with its threat, and the run passes once the threat is gone, nobody is left untended and every colonist is back at work, within 24 in-game hours for a raid and 3 for a fire",
    )
    parser.add_argument(
        "--goal",
        choices=[goal.value for goal in Goal],
        default=Goal.STAY_ALIVE_AND_FED.value,
        help="what a run of whole days must show at its end to pass; ignored with --scenario. " + "; ".join(f"{goal.value}: {text}" for goal, text in GOAL_HELP.items()),
    )
    parser.add_argument(
        "--hands-off",
        action="store_true",
        help="after setup, set the speed once and only read the game; refuse and count every other input",
    )
    return parser.parse_args(words)


def main():
    arguments = parse_command_line(sys.argv[1:])
    plan = RunPlan(
        run_id=arguments.id,
        save_name=arguments.save,
        pawn_minds_on=arguments.pawn_minds == "on",
        days=arguments.days,
        speed=arguments.speed,
        call_cap=arguments.call_cap,
        hands_off=arguments.hands_off,
        scenario=Scenario(arguments.scenario) if arguments.scenario else None,
        goal=Goal(arguments.goal),
    )
    run_game(game.call_game_tool_json, plan, run_paths(plan.run_id))


if __name__ == "__main__":
    main()
