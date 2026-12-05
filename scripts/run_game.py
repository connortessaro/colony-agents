import argparse
import json
import os
import re
import sys
import time
from dataclasses import dataclass, replace
from enum import Enum

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import game

TICKS_PER_DAY = 60000
MOD_ID = "mod-settings:connor.colonyagents:66032c084008d6f8"
PAWN_MINDS_SETTING = "PawnMindsPlay"
CALL_CAP_SETTING = "MostCallsPerDay"
DEFAULT_CALL_CAP = 250
SPEEDS = ("Normal", "Fast", "Superfast")
LONGEST_CHUNK_MS = game.LONGEST_RUN_MS
LONGEST_SUPERFAST_CHUNK_MS = game.LONGEST_SUPERFAST_RUN_MS
CHUNKS_WITHOUT_TIME_BEFORE_STOP = 3
SECONDS_TO_WAIT_FOR_COLONIST_AFTER_LOAD = 60
MIND_LOG_PATH = os.path.join(os.path.expanduser("~"), "colony-agents", "minds.jsonl")
RUNS_FOLDER = os.path.join(os.path.expanduser("~"), "colony-agents", "runs")
STATE_FILE_PATH = os.path.join(os.path.expanduser("~"), "colony-agents", "state.json")
PLAYER_LOG_PATH = os.path.join(
    os.path.expanduser("~"), "Library", "Application Support", "Ludeon Studios", "RimWorld by Ludeon Studios", "Logs", "Player.log"
)
GAME_ERROR_LINE = re.compile(r"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d+\s+ERROR \[[^\]]*\] (.*)$")

PAWN_STATUS_TOOL = "rimworld_colony_pawn_status"
GET_MOD_SETTINGS_TOOL = "rimworld_rimworld_get_mod_settings"
UPDATE_MOD_SETTINGS_TOOL = "rimworld_rimworld_update_mod_settings"
MAP_SUMMARY_TOOL = "rimworld_rimworld_get_map_summary"
LIST_BUILDINGS_TOOL = "rimworld_rimworld_list_buildings"
SAVE_TOOL = "rimworld_rimworld_save_game"
PAUSE_TOOL = "rimworld_rimworld_pause_game"
CELLS_INFO_TOOL = "rimworld_rimworld_get_cells_info"
UI_STATE_TOOL = "rimworld_rimworld_get_ui_state"
CLOSE_WINDOW_TOOL = "rimworld_rimworld_close_window"
UI_LAYOUT_TOOL = "rimworld_rimworld_get_ui_layout"
CLICK_UI_TARGET_TOOL = "rimworld_rimworld_click_ui_target"
SET_TIME_SPEED_TOOL = "rimworld_rimworld_set_time_speed"
READ_TOOLS = frozenset(
    {
        game.LIST_COLONISTS_TOOL,
        PAWN_STATUS_TOOL,
        GET_MOD_SETTINGS_TOOL,
        UI_STATE_TOOL,
        MAP_SUMMARY_TOOL,
        LIST_BUILDINGS_TOOL,
        CELLS_INFO_TOOL,
    }
)
TOOLS_ALLOWED_IN_A_HANDS_OFF_RUN = READ_TOOLS | {SAVE_TOOL}
NAMING_DIALOG_TYPE = "RimWorld.Dialog_NamePlayerFactionAndSettlement"
OVERSEER_STRIP_TYPE = "ColonyAgents.Game.OverseerStrip"
PLAY_BUTTON = "Play"
TAKE_CONTROL_BUTTON = "Take control"
MOST_WINDOWS_DISMISSED_BEFORE_A_CHUNK = 5
STALL_FLAGS = ("automationReady", "visualReady", "longEventPending", "playable", "paused")


class StopKind(Enum):
    NO_GAME = "no_game"
    ALL_DEAD = "all_dead"
    DAY_LIMIT = "day_limit"
    CALL_CAP = "call_cap"
    OVERSEER_STOPPED = "overseer_stopped"
    PAWN_MINDS_STOPPED = "pawn_minds_stopped"
    TIME_STOPPED = "time_stopped"


@dataclass(frozen=True)
class Stop:
    kind: StopKind
    because: str


@dataclass
class RunPlan:
    run_id: str
    save_name: str
    overseer_on: bool
    pawn_minds_on: bool
    days: int
    speed: str
    call_cap: int | None
    hands_off: bool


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
        record for record in records if day_number(record.get("tick", 0)) == day and "kind" not in record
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


def usable_meals_in_state_file(state_path):
    if not os.path.exists(state_path):
        return None
    with open(state_path) as state_file:
        return json.load(state_file).get("usableMeals")


def farm_in_state_file(state_path):
    if not os.path.exists(state_path):
        return {}
    with open(state_path) as state_file:
        state = json.load(state_file)
    return {key: state[key] for key in ("growingCells", "cropsSown") if key in state}


def overseer_stop_reason_in_state_file(state_path):
    if not os.path.exists(state_path):
        return None
    with open(state_path) as state_file:
        state = json.load(state_file)
    return state.get("overseerStopReason") if state.get("overseerStatus") == "stopped" else None


def scorecard_line(day, colonists_reply, pawn_status_reply, map_summary_reply, building_replies, records, stop, usable_meals):
    return {
        "day": day,
        "tick": game_tick(colonists_reply),
        "alive": not every_colonist_died(colonists_reply),
        "livingColonists": len(game.living_colonist_names(colonists_reply)),
        "colonists": [colonist_score(pawn) for pawn in pawn_status_reply.get("pawns", [])],
        "usableMeals": usable_meals,
        "stockedItemsWealth": stocked_items_wealth(map_summary_reply),
        "buildings": building_counts(building_replies),
        **model_usage_for_day(records, day),
        "stopKind": stop.kind.value if stop else None,
        "stoppedBecause": stop.because if stop else None,
    }


def every_colonist_died(colonists_reply):
    return not game.living_colonist_names(colonists_reply)


def day_limit_passed(tick, last_day):
    return day_number(tick) > last_day


def calls_allowed_for_colony(call_cap, colonist_count):
    return call_cap * max(1, colonist_count)


def call_cap_reached(records, day, call_cap, colonist_count):
    return model_usage_for_day(records, day)["modelCalls"] >= calls_allowed_for_colony(call_cap, colonist_count)


def turned_itself_off(settings_reply, setting, wanted_on):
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


class HandsOffGuard:
    def __init__(self, call_tool):
        self.call_tool = call_tool
        self.day = None
        self.interventions = []

    def call(self, tool, arguments):
        if tool in TOOLS_ALLOWED_IN_A_HANDS_OFF_RUN:
            return self.call_tool(tool, arguments)
        self.interventions.append({"tool": tool, "arguments": arguments, "day": self.day})
        return {"success": False, "message": f"REFUSED: a hands-off run sends no {tool} after setup"}


def stop_reason(
    colonists_reply,
    settings_reply,
    records,
    tick,
    last_day,
    call_cap,
    overseer_wanted_on,
    pawn_minds_wanted_on,
    recent_ticks,
    overseer_stopped_because=None,
):
    day = day_number(tick)
    if not game.game_is_loaded(colonists_reply):
        return Stop(StopKind.NO_GAME, "no game is loaded")
    if every_colonist_died(colonists_reply):
        return Stop(StopKind.ALL_DEAD, "every colonist died")
    if day_limit_passed(tick, last_day):
        return Stop(StopKind.DAY_LIMIT, f"the day limit passed: day {last_day} was the last day")
    colonist_count = len(game.living_colonist_names(colonists_reply))
    if pawn_minds_wanted_on and call_cap_reached(records, day, call_cap, colonist_count):
        total = calls_allowed_for_colony(call_cap, colonist_count)
        return Stop(
            StopKind.CALL_CAP,
            f"the call cap of {total} model calls on day {day} was reached ({call_cap} for each of {colonist_count} colonists)",
        )
    if overseer_wanted_on and overseer_stopped_because is not None:
        return Stop(StopKind.OVERSEER_STOPPED, f"the overseer turned itself off: {overseer_stopped_because}")
    if turned_itself_off(settings_reply, PAWN_MINDS_SETTING, pawn_minds_wanted_on):
        return Stop(
            StopKind.PAWN_MINDS_STOPPED,
            f"the AI minds turned themselves off: the reason is on a [ColonyAgents] AI minds turned off line in {PLAYER_LOG_PATH}",
        )
    if time_stopped(recent_ticks):
        return Stop(
            StopKind.TIME_STOPPED,
            f"time stopped passing: the tick stayed at {tick} for {CHUNKS_WITHOUT_TIME_BEFORE_STOP} runs, a window may be open",
        )
    return None


def chunk_speed_and_length(speed):
    if speed == "Superfast":
        return speed, LONGEST_SUPERFAST_CHUNK_MS
    return speed, LONGEST_CHUNK_MS


def stall_report(call_tool):
    state = call_tool(CELLS_INFO_TOOL, {"x": 0, "z": 0}).get("state", {})
    return ", ".join(f"{flag}={state.get(flag)}" for flag in STALL_FLAGS)


def require_success(reply, what):
    if not reply.get("success"):
        raise SystemExit(f"STOPPED: {what} failed: {reply.get('message') or reply}")
    return reply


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
    reply = require_success(
        call_tool(UPDATE_MOD_SETTINGS_TOOL, {"modId": MOD_ID, "values": values, "write": True}),
        "setting the Colony Agents switches",
    )
    return setting_value(reply, CALL_CAP_SETTING) or DEFAULT_CALL_CAP


def hand_the_overseer(call_tool, overseer_on):
    shown_when_done, to_press = (TAKE_CONTROL_BUTTON, PLAY_BUTTON) if overseer_on else (PLAY_BUTTON, TAKE_CONTROL_BUTTON)
    if button_target(call_tool, OVERSEER_STRIP_TYPE, shown_when_done):
        return
    target = button_target(call_tool, OVERSEER_STRIP_TYPE, to_press)
    if target is None:
        raise SystemExit(f"STOPPED: no {OVERSEER_STRIP_TYPE} window with a {to_press} button is on screen")
    require_success(call_tool(CLICK_UI_TARGET_TOOL, {"targetId": target}), f"pressing {to_press} on the overseer strip")
    if button_target(call_tool, OVERSEER_STRIP_TYPE, shown_when_done) is None:
        raise SystemExit(f"STOPPED: the overseer strip did not show {shown_when_done} after {to_press} was pressed")


def button_target(call_tool, window_type, label):
    for surface in game.fetch_ui_surfaces(call_tool):
        if surface.get("type") != window_type:
            continue
        for element in surface.get("elements", []):
            if element.get("actionable") and element.get("label") == label:
                return element["targetId"]
    return None


def button_that_dismisses(call_tool, window):
    if window["type"] == NAMING_DIALOG_TYPE:
        return button_target(call_tool, window["type"], "OK")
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


def play_chunk(call_tool, speed, duration_ms):
    arguments = {"durationMs": duration_ms, "speed": speed}
    refusal = game.long_run_refusal(game.PLAY_FOR_TOOL, arguments)
    if refusal:
        raise SystemExit(refusal)
    call_tool(game.PLAY_FOR_TOOL, arguments)


def let_time_pass(call_tool, plan):
    speed, duration_ms = chunk_speed_and_length(plan.speed)
    if plan.hands_off:
        time.sleep(duration_ms / 1000)
        return
    for window_type in dismiss_pausing_windows(call_tool):
        print(f"closed the pausing window {window_type} before the next run", flush=True)
    play_chunk(call_tool, speed, duration_ms)


def read_all_buildings(call_tool):
    replies = []
    offset = 0
    while offset is not None:
        reply = call_tool(LIST_BUILDINGS_TOOL, {"playerOnly": True, "offset": offset})
        replies.append(reply)
        offset = reply.get("page", {}).get("nextOffset")
    return replies


def finish_day(call_tool, plan, run_folder, day, colonists_reply, pawn_status_reply, records, stop, game_errors):
    line = scorecard_line(
        day,
        colonists_reply,
        pawn_status_reply,
        call_tool(MAP_SUMMARY_TOOL, {}),
        read_all_buildings(call_tool),
        records,
        stop,
        usable_meals_in_state_file(STATE_FILE_PATH),
    )
    line.update(farm_in_state_file(STATE_FILE_PATH))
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


def run_game(call_tool, plan, log_path, run_folder):
    if os.path.exists(os.path.join(run_folder, "days.jsonl")):
        raise SystemExit(f"STOPPED: {run_folder} already holds a run. Pick another --id.")
    os.makedirs(run_folder, exist_ok=True)
    load_save(call_tool, plan.save_name)
    wait_for_colonist_then_pause(call_tool)
    call_cap = set_mod_switches(call_tool, plan.pawn_minds_on, plan.call_cap)
    hand_the_overseer(call_tool, plan.overseer_on)
    log_offset = log_size(log_path)
    records = []
    game_log_offset = log_size(PLAYER_LOG_PATH)
    game_errors = []
    colonists_reply = call_tool(game.LIST_COLONISTS_TOOL, {})
    starting_names = game.living_colonist_names(colonists_reply)
    pawn_status_reply = call_tool(PAWN_STATUS_TOOL, {})
    day = day_number(game_tick(colonists_reply))
    last_day = day + plan.days - 1
    recent_ticks = [game_tick(colonists_reply)]
    guard = HandsOffGuard(call_tool)
    if plan.hands_off:
        call_tool(SET_TIME_SPEED_TOOL, {"speed": plan.speed})
        call_tool = guard.call
    while True:
        guard.day = day
        let_time_pass(call_tool, plan)
        colonists_reply = call_tool(game.LIST_COLONISTS_TOOL, {})
        pawn_status_reply = call_tool(PAWN_STATUS_TOOL, {})
        settings_reply = call_tool(GET_MOD_SETTINGS_TOOL, {"modId": MOD_ID})
        new_records, log_offset = read_new_log_records(log_path, log_offset)
        records.extend(new_records)
        keep_run_mind_lines(run_folder, new_records)
        new_game_errors, game_log_offset = read_new_game_errors(PLAYER_LOG_PATH, game_log_offset)
        game_errors.extend(new_game_errors)
        tick = game_tick(colonists_reply)
        recent_ticks.append(tick)
        stop = stop_reason(
            colonists_reply,
            settings_reply,
            records,
            tick,
            last_day,
            call_cap,
            plan.overseer_on,
            plan.pawn_minds_on,
            recent_ticks,
            overseer_stopped_because=overseer_stop_reason_in_state_file(STATE_FILE_PATH),
        )
        if stop and stop.kind is StopKind.TIME_STOPPED:
            because = stop.because
            if plan.hands_off:
                because = f"{because}; pausing windows: {pausing_window_names(call_tool)}"
            stop = replace(stop, because=f"{because}; game flags: {stall_report(call_tool)}")
        if day_number(tick) > day and not stop:
            finish_day(call_tool, plan, run_folder, day, colonists_reply, pawn_status_reply, records, None, game_errors)
            game_errors = []
        if stop:
            line = finish_day(call_tool, plan, run_folder, day, colonists_reply, pawn_status_reply, records, stop, game_errors)
            print("STOPPED: " + stop.because, flush=True)
            stopped_early_because = None if day_limit_passed(tick, last_day) else stop.because
            living_names = game.living_colonist_names(colonists_reply)
            failures = gate_failures(starting_names, living_names, line["usableMeals"], stopped_early_because)
            failures += intervention_failures(guard.interventions)
            verdict = {"passed": not failures, "failures": failures, "stopKind": stop.kind.value}
            if plan.hands_off:
                verdict["interventions"] = guard.interventions
            write_verdict(run_folder, verdict)
            return stop
        day = day_number(tick)


def parse_command_line(words):
    parser = argparse.ArgumentParser(
        description="Play a RimWorld save with no human input, score every in-game day and save the game each day."
    )
    parser.add_argument("--id", default=time.strftime("%Y%m%d-%H%M%S"), help="run name, used in the folder and save names")
    parser.add_argument("--save", default="starting-save-3", help="save to load first")
    parser.add_argument("--overseer", choices=("on", "off"), default="off", help="whether the overseer plays the colony in this run")
    parser.add_argument("--pawn-minds", choices=("on", "off"), default="off", help="whether AI minds play the colonists in this run")
    parser.add_argument("--days", type=int, default=5, help="how many in-game days to play")
    parser.add_argument("--speed", choices=SPEEDS, default="Normal")
    parser.add_argument("--call-cap", type=int, default=None, help="set the mod's most model calls per colonist per in-game day")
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
        overseer_on=arguments.overseer == "on",
        pawn_minds_on=arguments.pawn_minds == "on",
        days=arguments.days,
        speed=arguments.speed,
        call_cap=arguments.call_cap,
        hands_off=arguments.hands_off,
    )
    run_game(game.call_game_tool_json, plan, MIND_LOG_PATH, os.path.join(RUNS_FOLDER, plan.run_id))


if __name__ == "__main__":
    main()
