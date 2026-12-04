import argparse
import json
import os
import re
import sys
import time
from dataclasses import dataclass

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import game

TICKS_PER_DAY = 60000
MOD_ID = "mod-settings:connor.colonyagents:66032c084008d6f8"
SWITCH_SETTING = "AgentsPlay"
PERSONAL_ACTIONS_ONLY_SETTING = "PersonalActionsOnly"
FILTERED_TOOLS_SETTING = "FilterToolsByWhatWorksNow"
LOOK_SOIL_SETTING = "OfferLookSoil"
START_FARM_SETTING = "OfferStartFarm"
EXTRA_TOOLS = ("none", "look_soil", "start_farm")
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

LIST_COLONISTS_TOOL = "rimworld_rimworld_list_colonists"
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
NAMING_DIALOG_TYPE = "RimWorld.Dialog_NamePlayerFactionAndSettlement"
MOST_WINDOWS_DISMISSED_BEFORE_A_CHUNK = 5
STALL_FLAGS = ("automationReady", "visualReady", "longEventPending", "playable", "paused")


@dataclass
class RunPlan:
    run_id: str
    save_name: str
    agents_on: bool
    personal_actions_only: bool
    filtered_tools: bool
    days: int
    speed: str
    call_cap: int | None
    extra_tool: str = "none"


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
    records_of_day = [record for record in records if day_number(record.get("tick", 0)) == day]
    return {
        "modelCalls": len(records_of_day),
        "promptTokens": sum(record.get("promptTokens", 0) for record in records_of_day),
        "completionTokens": sum(record.get("completionTokens", 0) for record in records_of_day),
        "errors": sum(1 for record in records_of_day if record.get("error")),
    }


def living_colonist_names(colonists_reply):
    return [
        colonist["name"]
        for colonist in colonists_reply.get("colonists", [])
        if not colonist.get("dead") and colonist.get("factionIsPlayer")
    ]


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


def meals_in_state_file(state_path):
    if not os.path.exists(state_path):
        return None
    with open(state_path) as state_file:
        return json.load(state_file)["meals"]


def farm_in_state_file(state_path):
    if not os.path.exists(state_path):
        return {}
    with open(state_path) as state_file:
        state = json.load(state_file)
    return {key: state[key] for key in ("growingCells", "cropsSown") if key in state}


def scorecard_line(day, colonists_reply, pawn_status_reply, map_summary_reply, building_replies, records, stopped_because, meals):
    return {
        "day": day,
        "tick": game_tick(colonists_reply),
        "alive": not every_colonist_died(colonists_reply),
        "livingColonists": len(living_colonist_names(colonists_reply)),
        "colonists": [colonist_score(pawn) for pawn in pawn_status_reply.get("pawns", [])],
        "foodStock": meals,
        "stockedItemsWealth": stocked_items_wealth(map_summary_reply),
        "buildings": building_counts(building_replies),
        **model_usage_for_day(records, day),
        "stoppedBecause": stopped_because,
    }


def game_is_loaded(colonists_reply):
    return bool(colonists_reply.get("state", {}).get("hasCurrentGame"))


def every_colonist_died(colonists_reply):
    return not living_colonist_names(colonists_reply)


def day_limit_passed(tick, last_day):
    return day_number(tick) > last_day


def calls_allowed_for_colony(call_cap, colonist_count):
    return call_cap * max(1, colonist_count)


def call_cap_reached(records, day, call_cap, colonist_count):
    return model_usage_for_day(records, day)["modelCalls"] >= calls_allowed_for_colony(call_cap, colonist_count)


def agents_turned_themselves_off(settings_reply, agents_wanted_on):
    return agents_wanted_on and setting_value(settings_reply, SWITCH_SETTING) is not True


def time_stopped(recent_ticks):
    last_ticks = recent_ticks[-(CHUNKS_WITHOUT_TIME_BEFORE_STOP + 1):]
    return len(last_ticks) > CHUNKS_WITHOUT_TIME_BEFORE_STOP and len(set(last_ticks)) == 1


def stop_reason(colonists_reply, settings_reply, records, tick, last_day, call_cap, agents_wanted_on, recent_ticks):
    day = day_number(tick)
    if not game_is_loaded(colonists_reply):
        return "no game is loaded"
    if every_colonist_died(colonists_reply):
        return "every colonist died"
    if day_limit_passed(tick, last_day):
        return f"the day limit passed: day {last_day} was the last day"
    colonist_count = len(living_colonist_names(colonists_reply))
    if agents_wanted_on and call_cap_reached(records, day, call_cap, colonist_count):
        total = calls_allowed_for_colony(call_cap, colonist_count)
        return f"the call cap of {total} model calls on day {day} was reached ({call_cap} for each of {colonist_count} colonists)"
    if agents_turned_themselves_off(settings_reply, agents_wanted_on):
        return f"Colony Agents turned itself off: the reason is on a [ColonyAgents] turned off line in {PLAYER_LOG_PATH}"
    if time_stopped(recent_ticks):
        return f"time stopped passing: the tick stayed at {tick} for {CHUNKS_WITHOUT_TIME_BEFORE_STOP} runs, a window may be open"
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
    if os.environ.get("GAME_FORCE_LOAD") != "1":
        colonists_reply = call_tool(LIST_COLONISTS_TOOL, {})
        refusal = game.load_refusal(
            os.path.exists(game.LOAD_PERMISSION_FILE),
            living_colonist_names(colonists_reply),
            game_is_loaded(colonists_reply),
        )
        if refusal:
            raise SystemExit(refusal)
    load_arguments = {"saveName": save_name, "readiness": "visual", "pauseIfNeeded": True}
    require_success(call_tool(game.LOAD_TOOL, load_arguments), f"loading {save_name}")
    if os.path.exists(game.LOAD_PERMISSION_FILE):
        os.remove(game.LOAD_PERMISSION_FILE)


def wait_for_colonist_then_pause(call_tool):
    for _ in range(SECONDS_TO_WAIT_FOR_COLONIST_AFTER_LOAD):
        if living_colonist_names(call_tool(LIST_COLONISTS_TOOL, {})):
            call_tool(PAUSE_TOOL, {})
            return
        time.sleep(1)
    raise SystemExit(f"STOPPED: no colonist appeared within {SECONDS_TO_WAIT_FOR_COLONIST_AFTER_LOAD} seconds of loading the save")


def set_mod_switch(call_tool, agents_on, personal_actions_only, filtered_tools, call_cap, extra_tool="none"):
    values = {
        SWITCH_SETTING: agents_on,
        PERSONAL_ACTIONS_ONLY_SETTING: personal_actions_only,
        FILTERED_TOOLS_SETTING: filtered_tools,
        LOOK_SOIL_SETTING: extra_tool == "look_soil",
        START_FARM_SETTING: extra_tool == "start_farm",
    }
    if call_cap is not None:
        values[CALL_CAP_SETTING] = call_cap
    reply = require_success(
        call_tool(UPDATE_MOD_SETTINGS_TOOL, {"modId": MOD_ID, "values": values, "write": True}),
        "setting the Colony Agents switch",
    )
    return setting_value(reply, CALL_CAP_SETTING) or DEFAULT_CALL_CAP


def ok_button_target(call_tool, window_type):
    for surface in call_tool(UI_LAYOUT_TOOL, {}).get("surfaces", []):
        if surface.get("type") != window_type:
            continue
        for element in surface.get("elements", []):
            if element.get("actionable") and element.get("label") == "OK":
                return element["targetId"]
    return None


def dismiss_pausing_windows(call_tool):
    dismissed = []
    for _ in range(MOST_WINDOWS_DISMISSED_BEFORE_A_CHUNK):
        windows = call_tool(UI_STATE_TOOL, {}).get("windows", [])
        pausing_types = [window["type"] for window in windows if window.get("forcePause")]
        if not pausing_types:
            break
        window_type = pausing_types[0]
        ok_target = ok_button_target(call_tool, window_type) if window_type == NAMING_DIALOG_TYPE else None
        if ok_target:
            call_tool(CLICK_UI_TARGET_TOOL, {"targetId": ok_target})
        else:
            call_tool(CLOSE_WINDOW_TOOL, {"windowType": window_type})
        dismissed.append(window_type)
    return dismissed


def play_chunk(call_tool, speed, duration_ms):
    arguments = {"durationMs": duration_ms, "speed": speed}
    refusal = game.long_run_refusal(game.PLAY_FOR_TOOL, arguments)
    if refusal:
        raise SystemExit(refusal)
    call_tool(game.PLAY_FOR_TOOL, arguments)


def read_all_buildings(call_tool):
    replies = []
    offset = 0
    while offset is not None:
        reply = call_tool(LIST_BUILDINGS_TOOL, {"playerOnly": True, "offset": offset})
        replies.append(reply)
        offset = reply.get("page", {}).get("nextOffset")
    return replies


def finish_day(call_tool, plan, run_folder, day, colonists_reply, pawn_status_reply, records, stopped_because, game_errors):
    line = scorecard_line(
        day,
        colonists_reply,
        pawn_status_reply,
        call_tool(MAP_SUMMARY_TOOL, {}),
        read_all_buildings(call_tool),
        records,
        stopped_because,
        meals_in_state_file(STATE_FILE_PATH),
    )
    line.update(farm_in_state_file(STATE_FILE_PATH))
    line.update(game_errors_line(game_errors))
    with open(os.path.join(run_folder, "days.jsonl"), "a") as days_file:
        days_file.write(json.dumps(line) + "\n")
    save_name = f"run-{plan.run_id}-day-{day}"
    require_success(call_tool(SAVE_TOOL, {"saveName": save_name}), f"saving {save_name}")
    print(
        f"day {day}: {line['livingColonists']} colonists living, model calls {line['modelCalls']}, "
        f"tokens {line['promptTokens']}+{line['completionTokens']}, errors {line['errors']}, "
        f"game errors {line['gameErrors']}, saved {save_name}",
        flush=True,
    )


def run_game(call_tool, plan, log_path, run_folder):
    if os.path.exists(os.path.join(run_folder, "days.jsonl")):
        raise SystemExit(f"STOPPED: {run_folder} already holds a run. Pick another --id.")
    os.makedirs(run_folder, exist_ok=True)
    load_save(call_tool, plan.save_name)
    wait_for_colonist_then_pause(call_tool)
    call_cap = set_mod_switch(
        call_tool, plan.agents_on, plan.personal_actions_only, plan.filtered_tools, plan.call_cap, plan.extra_tool
    )
    log_offset = log_size(log_path)
    records = []
    game_log_offset = log_size(PLAYER_LOG_PATH)
    game_errors = []
    colonists_reply = call_tool(LIST_COLONISTS_TOOL, {})
    pawn_status_reply = call_tool(PAWN_STATUS_TOOL, {})
    day = day_number(game_tick(colonists_reply))
    last_day = day + plan.days - 1
    recent_ticks = [game_tick(colonists_reply)]
    while True:
        speed, duration_ms = chunk_speed_and_length(plan.speed)
        for window_type in dismiss_pausing_windows(call_tool):
            print(f"closed the pausing window {window_type} before the next run", flush=True)
        play_chunk(call_tool, speed, duration_ms)
        colonists_reply = call_tool(LIST_COLONISTS_TOOL, {})
        pawn_status_reply = call_tool(PAWN_STATUS_TOOL, {})
        settings_reply = call_tool(GET_MOD_SETTINGS_TOOL, {"modId": MOD_ID})
        new_records, log_offset = read_new_log_records(log_path, log_offset)
        records.extend(new_records)
        keep_run_mind_lines(run_folder, new_records)
        new_game_errors, game_log_offset = read_new_game_errors(PLAYER_LOG_PATH, game_log_offset)
        game_errors.extend(new_game_errors)
        tick = game_tick(colonists_reply)
        recent_ticks.append(tick)
        reason = stop_reason(colonists_reply, settings_reply, records, tick, last_day, call_cap, plan.agents_on, recent_ticks)
        if reason and reason.startswith("time stopped passing"):
            reason = f"{reason}; game flags: {stall_report(call_tool)}"
        if reason or day_number(tick) > day:
            finish_day(call_tool, plan, run_folder, day, colonists_reply, pawn_status_reply, records, reason, game_errors)
            game_errors = []
        if reason:
            print("STOPPED: " + reason, flush=True)
            return reason
        day = day_number(tick)


def parse_command_line(words):
    parser = argparse.ArgumentParser(
        description="Play a RimWorld save with no human input, score every in-game day and save the game each day."
    )
    parser.add_argument("--id", default=time.strftime("%Y%m%d-%H%M%S"), help="run name, used in the folder and save names")
    parser.add_argument("--save", default="starting-save-3", help="save to load first")
    parser.add_argument("--agents", choices=("on", "off"), default="off", help="the Colony Agents switch for this run")
    parser.add_argument(
        "--tools",
        choices=("all", "personal", "filtered"),
        default="all",
        help="which tools the colonist-agents get: all of them, only the seven personal actions, or only the tools that can work now",
    )
    parser.add_argument("--days", type=int, default=5, help="how many in-game days to play")
    parser.add_argument("--speed", choices=SPEEDS, default="Normal")
    parser.add_argument(
        "--extra-tool",
        choices=EXTRA_TOOLS,
        default="none",
        help="offer one experimental farming tool: look_soil (where fertile soil is) or start_farm (code makes the farm)",
    )
    parser.add_argument("--call-cap", type=int, default=None, help="set the mod's most model calls per colonist per in-game day")
    return parser.parse_args(words)


def main():
    arguments = parse_command_line(sys.argv[1:])
    plan = RunPlan(
        run_id=arguments.id,
        save_name=arguments.save,
        agents_on=arguments.agents == "on",
        personal_actions_only=arguments.tools == "personal",
        filtered_tools=arguments.tools == "filtered",
        days=arguments.days,
        speed=arguments.speed,
        call_cap=arguments.call_cap,
        extra_tool=arguments.extra_tool,
    )
    run_game(game.call_game_tool_json, plan, MIND_LOG_PATH, os.path.join(RUNS_FOLDER, plan.run_id))


if __name__ == "__main__":
    main()
