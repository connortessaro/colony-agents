import json
import os
import random
import subprocess
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import game
import run_game

RECORDED_LIST_COLONISTS_ONE_ALIVE = {
    "colonists": [
        {
            "animal": False,
            "dead": False,
            "downed": False,
            "drafted": False,
            "factionIsPlayer": True,
            "fullName": "Zane 'Snorton' Norton",
            "job": "Wait_Wander",
            "name": "Snorton",
            "pawnId": "Thing_Human922",
            "position": {"x": 119, "z": 125},
            "spawned": True,
        }
    ],
    "count": 1,
    "state": {"hasCurrentGame": True, "paused": True, "programState": "Playing", "tick": 444, "timeSpeed": "Paused"},
    "success": True,
}

def three_colonists(dead_names=()):
    reply = json.loads(json.dumps(RECORDED_LIST_COLONISTS_ONE_ALIVE))
    first = reply["colonists"][0]
    reply["colonists"] = []
    for name in ("Anna", "Shad", "Stanley"):
        colonist = dict(first, name=name, fullName=name, dead=name in dead_names)
        reply["colonists"].append(colonist)
    reply["count"] = 3
    return reply


RECORDED_LIST_COLONISTS_NONE = {
    "colonists": [],
    "count": 0,
    "state": {"hasCurrentGame": True, "paused": True, "programState": "Playing", "tick": 90, "timeSpeed": "Paused"},
    "success": True,
}

RECORDED_PAWN_STATUS = {
    "pawns": [
        {
            "bleedRatePerDay": 0,
            "downed": False,
            "hediffs": [],
            "inBed": False,
            "job": "wandering.",
            "moodPercent": 52,
            "name": "Snorton",
            "needs": {"Beauty": 49, "Food": 79, "Mood": 52, "Sleep": 98},
            "pain": 0,
        }
    ],
    "state": {"hasCurrentGame": True, "paused": True, "programState": "Playing", "tick": 444, "timeSpeed": "Paused"},
    "success": True,
}

WOUNDED_PAWN_STATUS = {
    "pawns": [
        {
            "bleedRatePerDay": 35,
            "downed": True,
            "hediffs": [
                {"label": "Scratch", "part": "Left leg", "severity": 4.0, "tended": False, "bleeding": True},
                {"label": "Malnutrition", "part": None, "severity": 0.2, "tended": False, "bleeding": False},
            ],
            "moodPercent": 20,
            "name": "Snorton",
            "needs": {"Food": 5, "Mood": 20},
            "pain": 40,
        }
    ],
    "success": True,
}


def mod_settings_reply(pawn_minds_play, most_calls_per_day):
    return {
        "success": True,
        "requestedModId": run_game.MOD_ID,
        "settingsType": "ColonyAgents.Game.ColonyAgentsSettings",
        "root": {
            "name": None,
            "path": "",
            "valueKind": "object",
            "children": [
                {"name": "PawnMindsPlay", "path": "PawnMindsPlay", "valueKind": "boolean", "value": pawn_minds_play, "children": []},
                {"name": "MostCallsPerDay", "path": "MostCallsPerDay", "valueKind": "number", "value": most_calls_per_day, "children": []},
            ],
        },
        "topLevelSettingCount": 2,
    }


MAP_SUMMARY = {
    "success": True,
    "tick": 60100,
    "wealth": {"total": 2380.5, "items": 412.7, "buildings": 96.0, "pawns": 1871.8},
}

BUILDINGS_FIRST_PAGE = {
    "success": True,
    "buildings": [{"defName": "Campfire", "label": "Campfire"}, {"defName": "SleepingSpot", "label": "Sleeping spot"}],
    "page": {"offset": 0, "returned": 2, "total": 3, "nextOffset": 2},
}

BUILDINGS_LAST_PAGE = {
    "success": True,
    "buildings": [{"defName": "Campfire", "label": "Campfire"}],
    "page": {"offset": 2, "returned": 1, "total": 3, "nextOffset": None},
}


def mind_log_line(tick, prompt_tokens=1200, completion_tokens=80, error=""):
    return json.dumps(
        {
            "tick": tick,
            "colonist": "Snorton",
            "action": "eat",
            "result": "Done",
            "promptTokens": prompt_tokens,
            "completionTokens": completion_tokens,
            "error": error,
        }
    )


def test_day_number_starts_at_one_and_changes_every_60000_ticks():
    assert run_game.day_number(0) == 1
    assert run_game.day_number(59999) == 1
    assert run_game.day_number(60000) == 2
    assert run_game.day_number(299999) == 5


def test_log_text_keeps_a_half_written_last_line_for_later():
    text = mind_log_line(100) + "\n" + mind_log_line(200) + "\n" + '{"tick": 3'
    records, leftover = run_game.parse_log_text(text)
    assert [record["tick"] for record in records] == [100, 200]
    assert leftover == '{"tick": 3'


def test_new_log_lines_are_read_from_where_the_last_read_stopped(tmp_path):
    log_path = tmp_path / "minds.jsonl"
    log_path.write_text(mind_log_line(1) + "\n")
    offset = run_game.log_size(str(log_path))
    with open(log_path, "a") as log_file:
        log_file.write(mind_log_line(2) + "\n")
    records, next_offset = run_game.read_new_log_records(str(log_path), offset)
    assert [record["tick"] for record in records] == [2]
    assert next_offset == log_path.stat().st_size


def test_a_missing_log_has_size_zero_and_no_records(tmp_path):
    missing = str(tmp_path / "none.jsonl")
    assert run_game.log_size(missing) == 0
    assert run_game.read_new_log_records(missing, 0) == ([], 0)


def test_model_usage_counts_only_the_lines_of_that_day():
    records = [
        json.loads(mind_log_line(59000, 1000, 50)),
        json.loads(mind_log_line(60000, 1100, 60)),
        json.loads(mind_log_line(61000, 1200, 70, error="HTTP 500: server error")),
        json.loads(mind_log_line(120000, 999, 9)),
    ]
    assert run_game.model_usage_for_day(records, 2) == {
        "modelCalls": 2,
        "promptTokens": 2300,
        "completionTokens": 130,
        "errors": 1,
    }


def make_check(colonists_reply=RECORDED_LIST_COLONISTS_ONE_ALIVE, tick=None, **changes):
    reply = json.loads(json.dumps(colonists_reply))
    if tick is not None:
        reply["state"]["tick"] = tick
    values = {
        "colonists_reply": reply,
        "pawn_status_reply": RECORDED_PAWN_STATUS,
        "settings_reply": mod_settings_reply(False, 250),
        "colony_state": {},
        "records": [],
        "recent_ticks": [run_game.game_tick(reply) - 1000, run_game.game_tick(reply)],
    }
    values.update(changes)
    return run_game.Check(**values)


def make_start(last_day=5, call_cap=250):
    return run_game.RunStart(starting_names=["Snorton"], last_day=last_day, call_cap=call_cap)


def kind_of_stop(plan, check, start=None):
    stop = run_game.stop_reason(plan, start or make_start(), check)
    return stop.kind if stop else None


def test_scorecard_line_from_recorded_replies():
    records = [json.loads(mind_log_line(1000)), json.loads(mind_log_line(2000, error="the call failed: timeout"))]
    check = make_check(records=records, colony_state={"tick": 2500, "usableMeals": 12})
    line = run_game.scorecard_line(1, check, MAP_SUMMARY, [BUILDINGS_FIRST_PAGE, BUILDINGS_LAST_PAGE], None)
    assert line == {
        "day": 1,
        "tick": 444,
        "alive": True,
        "livingColonists": 1,
        "colonists": [
            {"name": "Snorton", "food": 79, "mood": 52, "downed": False, "pain": 0, "bleedRatePerDay": 0, "wounds": []}
        ],
        "usableMeals": 12,
        "stockedItemsWealth": 413,
        "buildings": {"Campfire": 2, "SleepingSpot": 1},
        "modelCalls": 2,
        "promptTokens": 2400,
        "completionTokens": 160,
        "errors": 1,
        "stopKind": None,
        "stoppedBecause": None,
    }


def state_with_meals(usable_meals):
    return {"tick": 2500, "usableMeals": usable_meals, "medicine": 1, "silver": 0, "wood": 30, "steel": 5}


def test_a_missing_state_file_reads_as_empty(tmp_path):
    assert run_game.read_state_file(str(tmp_path / "state.json")) == {}


def test_a_state_file_from_an_older_mod_build_gives_no_meal_count(tmp_path):
    state_path = tmp_path / "state.json"
    state_path.write_text(json.dumps({"tick": 2500, "meals": 90}))
    check = make_check(colony_state=run_game.read_state_file(str(state_path)))
    assert run_game.scorecard_line(1, check, MAP_SUMMARY, [], None)["usableMeals"] is None


STARTING_COLONISTS = ["Anna", "Shad", "Stanley"]


def test_the_gate_passes_when_every_starting_colonist_lives_and_six_meals_are_left():
    assert run_game.gate_failures(STARTING_COLONISTS, ["Anna", "Shad", "Stanley"], 6, None) == []


def test_the_gate_fails_on_five_meals_and_names_the_count_and_the_need():
    failures = run_game.gate_failures(STARTING_COLONISTS, ["Anna", "Shad", "Stanley"], 5, None)
    assert len(failures) == 1
    assert "5" in failures[0] and "6" in failures[0]


def test_the_gate_fails_for_each_starting_colonist_missing_from_the_living():
    failures = run_game.gate_failures(STARTING_COLONISTS, ["Anna", "Stanley", "Wanderer"], 40, None)
    assert len(failures) == 1
    assert "Shad" in failures[0]


def test_the_gate_fails_without_a_meal_count():
    failures = run_game.gate_failures(STARTING_COLONISTS, STARTING_COLONISTS, None, None)
    assert len(failures) == 1
    assert "state file" in failures[0]


def test_the_gate_fails_when_the_run_stopped_before_the_last_day_and_names_why():
    failures = run_game.gate_failures(STARTING_COLONISTS, STARTING_COLONISTS, 20, "time stopped passing")
    assert len(failures) == 1
    assert "time stopped passing" in failures[0]


def test_farm_progress_from_the_state_file_goes_into_the_day_line():
    check = make_check(colony_state={"tick": 2500, "usableMeals": 3, "growingCells": 140, "cropsSown": 62})
    line = run_game.scorecard_line(1, check, MAP_SUMMARY, [], None)
    assert (line["growingCells"], line["cropsSown"]) == (140, 62)


def test_an_older_state_file_without_farm_counts_adds_nothing():
    line = run_game.scorecard_line(1, make_check(colony_state={"tick": 2500, "usableMeals": 7}), MAP_SUMMARY, [], None)
    assert "growingCells" not in line and "cropsSown" not in line


def test_scorecard_line_lists_the_wounds_of_a_downed_colonist():
    line = run_game.scorecard_line(3, make_check(pawn_status_reply=WOUNDED_PAWN_STATUS), MAP_SUMMARY, [], None)
    colonist = line["colonists"][0]
    assert colonist["downed"] is True
    assert colonist["food"] == 5
    assert colonist["wounds"] == ["Scratch (Left leg)", "Malnutrition"]


ALL_DEAD = run_game.Stop(run_game.StopKind.ALL_DEAD, "every colonist died")
NO_PAWNS = {"pawns": [], "success": True}


def test_scorecard_line_after_death_says_not_alive_and_why_it_stopped():
    check = make_check(RECORDED_LIST_COLONISTS_NONE, pawn_status_reply=NO_PAWNS)
    line = run_game.scorecard_line(2, check, MAP_SUMMARY, [], ALL_DEAD)
    assert line["alive"] is False
    assert line["colonists"] == []
    assert line["stopKind"] == "all_dead"
    assert line["stoppedBecause"] == ALL_DEAD.because


def test_setting_values_are_read_from_the_settings_reply():
    reply = mod_settings_reply(False, 250)
    assert run_game.setting_value(reply, "PawnMindsPlay") is False
    assert run_game.setting_value(reply, "MostCallsPerDay") == 250
    assert run_game.setting_value(reply, "NoSuchSetting") is None


def test_every_colonist_died_when_no_living_player_colonist_is_listed():
    assert run_game.every_colonist_died(RECORDED_LIST_COLONISTS_NONE) is True
    assert run_game.every_colonist_died(RECORDED_LIST_COLONISTS_ONE_ALIVE) is False
    dead_colonist = json.loads(json.dumps(RECORDED_LIST_COLONISTS_ONE_ALIVE))
    dead_colonist["colonists"][0]["dead"] = True
    assert run_game.every_colonist_died(dead_colonist) is True


def test_the_colony_lives_while_one_of_three_colonists_lives():
    assert run_game.every_colonist_died(three_colonists()) is False
    assert run_game.every_colonist_died(three_colonists(dead_names=("Anna", "Shad"))) is False
    assert run_game.every_colonist_died(three_colonists(dead_names=("Anna", "Shad", "Stanley"))) is True


def test_scorecard_line_counts_living_colonists_and_stays_alive_while_one_lives():
    line = run_game.scorecard_line(4, make_check(three_colonists(dead_names=("Shad", "Stanley"))), MAP_SUMMARY, [], None)
    assert line["alive"] is True
    assert line["livingColonists"] == 1
    all_three = run_game.scorecard_line(4, make_check(three_colonists()), MAP_SUMMARY, [], None)
    assert all_three["livingColonists"] == 3
    none = run_game.scorecard_line(5, make_check(RECORDED_LIST_COLONISTS_NONE, pawn_status_reply=NO_PAWNS), MAP_SUMMARY, [], ALL_DEAD)
    assert none["alive"] is False
    assert none["livingColonists"] == 0


def test_no_game_loaded_is_its_own_stop_not_a_death():
    main_menu = {"colonists": [], "state": {"hasCurrentGame": False}, "success": True}
    assert kind_of_stop(make_plan(), make_check(main_menu, tick=1000)) is run_game.StopKind.NO_GAME


def test_stop_when_the_colonist_dies():
    assert kind_of_stop(make_plan(), make_check(RECORDED_LIST_COLONISTS_NONE)) is run_game.StopKind.ALL_DEAD


def test_day_limit_passes_only_after_the_last_day_ends():
    assert run_game.day_limit_passed(5 * 60000 - 1, 5) is False
    assert run_game.day_limit_passed(5 * 60000, 5) is True


def test_stop_when_the_day_limit_passes():
    assert kind_of_stop(make_plan(), make_check(tick=300100), make_start(last_day=5)) is run_game.StopKind.DAY_LIMIT


def test_call_cap_is_reached_at_the_cap_and_not_one_call_before():
    records = [json.loads(mind_log_line(1000 + index)) for index in range(3)]
    assert run_game.call_cap_reached(records, 1, 3, 1) is True
    assert run_game.call_cap_reached(records[:2], 1, 3, 1) is False
    assert run_game.call_cap_reached(records, 2, 3, 1) is False


def test_call_cap_is_per_colonist_so_three_colonists_get_three_times_the_calls():
    records = [json.loads(mind_log_line(1000 + index)) for index in range(3)]
    assert run_game.call_cap_reached(records, 1, 1, 3) is True
    assert run_game.call_cap_reached(records, 1, 1, 4) is False
    assert run_game.call_cap_reached(records, 1, 2, 2) is False


def test_the_default_save_is_the_three_colonist_start():
    assert run_game.parse_command_line([]).save == "starting-save-3"


THREE_MIND_CALLS = [json.loads(mind_log_line(1000 + index)) for index in range(3)]


def test_stop_when_the_call_cap_trips_with_pawn_minds_on():
    check = make_check(tick=2000, records=THREE_MIND_CALLS, settings_reply=mod_settings_reply(True, 3))
    assert kind_of_stop(make_plan(pawn_minds_on=True), check, make_start(call_cap=3)) is run_game.StopKind.CALL_CAP


def test_three_colonists_stop_at_three_times_the_cap():
    check = make_check(three_colonists(), tick=2000, records=THREE_MIND_CALLS, settings_reply=mod_settings_reply(True, 1))
    assert kind_of_stop(make_plan(pawn_minds_on=True), check, make_start(call_cap=1)) is run_game.StopKind.CALL_CAP


def test_stop_when_the_pawn_minds_switch_was_turned_off():
    check = make_check(tick=2000, settings_reply=mod_settings_reply(False, 250))
    assert kind_of_stop(make_plan(pawn_minds_on=True), check) is run_game.StopKind.PAWN_MINDS_STOPPED


def test_stop_with_the_reason_when_the_minds_stopped_in_this_game():
    check = make_check(
        tick=2000,
        settings_reply=mod_settings_reply(True, 250),
        colony_state={"mindsStoppedBecause": "the service refused the key (HTTP 401)"},
    )
    stop = run_game.stop_reason(make_plan(pawn_minds_on=True), make_start(), check)
    assert stop is not None and stop.kind is run_game.StopKind.PAWN_MINDS_STOPPED
    assert "HTTP 401" in stop.because


def test_minds_that_were_never_wanted_on_do_not_stop_the_run_when_the_game_says_they_stopped():
    check = make_check(tick=2000, colony_state={"mindsStoppedBecause": "the model file is missing"})
    assert kind_of_stop(make_plan(), check) is None


def test_an_empty_stop_reason_does_not_stop_the_run():
    check = make_check(tick=2000, settings_reply=mod_settings_reply(True, 250), colony_state={"mindsStoppedBecause": ""})
    assert kind_of_stop(make_plan(pawn_minds_on=True), check) is None


def test_a_switch_that_was_never_wanted_on_does_not_stop_the_run():
    check = make_check(tick=2000, settings_reply=mod_settings_reply(False, 250))
    assert kind_of_stop(make_plan(), check) is None


def test_stop_when_time_stops_passing():
    stalled = [5000, 5000, 5000, 5000]
    assert run_game.time_stopped(stalled) is True
    assert run_game.time_stopped([4000, 5000, 5000, 5000]) is False
    assert kind_of_stop(make_plan(), make_check(tick=5000, recent_ticks=stalled)) is run_game.StopKind.TIME_STOPPED


def test_normal_and_fast_chunks_are_25_seconds():
    assert run_game.chunk_length_ms("Normal") == 25000
    assert run_game.chunk_length_ms("Fast") == 25000


def test_superfast_chunk_is_10_seconds_whatever_the_food():
    assert run_game.chunk_length_ms("Superfast") == 10000


def test_every_chunk_passes_the_wrapper_guards():
    for speed in run_game.SPEEDS:
        duration_ms = run_game.chunk_length_ms(speed)
        assert game.long_run_refusal(game.PLAY_FOR_TOOL, {"durationMs": duration_ms}) is None
        assert game.fast_run_refusal(speed, duration_ms) is None


NAMING_DIALOG = run_game.NAMING_DIALOG_TYPE
NAMING_OPTIONS = run_game.DEBUG_OPTIONS_WINDOW_TYPE
NAMING_DIALOG_OPENS_AT_TICK = int(4.3 * 60000)
SETUP_CLICKS = [{"targetId": "faction-and-base"}, {"targetId": "ok-of-" + NAMING_DIALOG}]


def test_setup_names_the_faction_and_its_settlement_before_time_starts(paths, capsys):
    fake = FakeGame(paths)
    run_game.run_game(fake.call, make_plan(), paths)
    assert fake.colony_named
    assert fake.tools_called(run_game.EXECUTE_DEBUG_ACTION_TOOL) == [{"path": run_game.NAMING_OPTIONS_DEBUG_ACTION}]
    assert fake.tools_called(run_game.CLICK_UI_TARGET_TOOL) == SETUP_CLICKS
    tools_in_order = [tool for tool, arguments in fake.calls]
    last_setup_click = len(tools_in_order) - 1 - tools_in_order[::-1].index(run_game.CLICK_UI_TARGET_TOOL)
    assert last_setup_click < tools_in_order.index(game.PLAY_FOR_TOOL)
    assert "named the faction" in capsys.readouterr().out


def test_a_colony_left_unnamed_meets_the_naming_dialog_at_day_four(paths):
    fake = FakeGame(paths, start_tick=NAMING_DIALOG_OPENS_AT_TICK - 1)
    fake.pass_one_chunk()
    assert fake.windows == [NAMING_DIALOG]


def test_setup_stops_before_time_starts_when_the_naming_options_lack_faction_and_settlement(paths):
    fake = FakeGame(paths)
    fake.window_buttons[NAMING_OPTIONS] = [{"label": "  Faction", "actionable": True, "targetId": "faction"}]
    with pytest.raises(SystemExit, match="Faction and faction base") as stopped:
        run_game.run_game(fake.call, make_plan(), paths)
    assert NAMING_OPTIONS in str(stopped.value)
    assert fake.tools_called(game.PLAY_FOR_TOOL) == []
    assert fake.tools_called(run_game.SET_TIME_SPEED_TOOL) == []


def test_setup_stops_when_rimworld_refuses_the_names_and_keeps_its_dialog_open(paths):
    fake = FakeGame(paths)
    fake.window_buttons[NAMING_DIALOG] = [{"label": "OK", "actionable": True, "targetId": "ok-of-" + NAMING_DIALOG, "keepsTheWindowOpen": True}]
    with pytest.raises(SystemExit, match="refused the names"):
        run_game.run_game(fake.call, make_plan(), paths)
    assert fake.tools_called(game.PLAY_FOR_TOOL) == []


def test_a_pausing_window_is_closed_not_confirmed(paths):
    fake = FakeGame(paths, pausing_windows=["RimWorld.Dialog_Trade"])
    run_game.run_game(fake.call, make_plan(), paths)
    assert fake.tools_called(run_game.CLICK_UI_TARGET_TOOL) == SETUP_CLICKS
    assert fake.tools_called(run_game.CLOSE_WINDOW_TOOL) == [{"windowType": "RimWorld.Dialog_Trade"}]


def test_several_pausing_windows_are_all_closed(paths):
    fake = FakeGame(paths, pausing_windows=["RimWorld.Dialog_Trade", "Verse.Dialog_MessageBox"])
    stop = run_game.run_game(fake.call, make_plan(), paths)
    assert stop.kind is run_game.StopKind.DAY_LIMIT
    assert fake.windows == []


CHOICE_DIALOG = "RimWorld.Dialog_NodeTreeWithFactionInfo"


def test_a_choice_dialog_that_cannot_be_closed_gets_postpone_pressed(paths):
    fake = FakeGame(paths, pausing_windows=[CHOICE_DIALOG])
    fake.window_buttons[CHOICE_DIALOG] = [
        {"label": "Accept", "actionable": True, "targetId": "accept"},
        {"label": "Reject", "actionable": True, "targetId": "reject"},
        {"label": "Postpone", "actionable": True, "targetId": "postpone"},
    ]
    fake.windows_closed_only_by_a_button.add(CHOICE_DIALOG)
    stop = run_game.run_game(fake.call, make_plan(), paths)
    assert stop.kind is run_game.StopKind.DAY_LIMIT
    assert fake.tools_called(run_game.CLICK_UI_TARGET_TOOL) == SETUP_CLICKS + [{"targetId": "postpone"}]


def test_no_window_means_no_close_calls(paths):
    fake = FakeGame(paths)
    run_game.run_game(fake.call, make_plan(), paths)
    assert fake.tools_called(run_game.CLOSE_WINDOW_TOOL) == []


def test_ultrafast_is_not_a_choice():
    assert "Ultrafast" not in run_game.SPEEDS
    with pytest.raises(SystemExit):
        run_game.parse_command_line(["--speed", "Ultrafast"])


class FakeGame:
    def __init__(self, paths, start_tick=444, ticks_per_chunk=25000, death_tick=None, calls_per_chunk=0, empty_lists_after_load=0, pausing_windows=(), game_log_lines_per_chunk=(), colony_state=None):
        self.paths = paths
        self.colony_state = colony_state
        self.game_log_lines_per_chunk = game_log_lines_per_chunk
        self.windows = list(pausing_windows)
        self.window_buttons = {}
        self.windows_closed_only_by_a_button = set()
        self.empty_lists_after_load = empty_lists_after_load
        self.tick = start_tick
        self.ticks_per_chunk = ticks_per_chunk
        self.death_tick = death_tick
        self.calls_per_chunk = calls_per_chunk
        self.pawn_minds_play = False
        self.most_calls_per_day = 250
        self.calls = []
        self.saves = []
        self.speed = "Paused"
        self.colony_named = False

    def buttons_of(self, window_type):
        if window_type == NAMING_OPTIONS and window_type not in self.window_buttons:
            return [
                {"label": "  Faction", "actionable": True, "targetId": "faction"},
                {"label": "  Faction base", "actionable": True, "targetId": "faction-base"},
                {"label": "  Faction and faction base", "actionable": True, "targetId": "faction-and-base"},
            ]
        return self.window_buttons.get(window_type, [{"label": "OK", "actionable": True, "targetId": "ok-of-" + window_type}])

    def alive(self):
        return self.death_tick is None or self.tick < self.death_tick

    def state(self):
        return {"hasCurrentGame": True, "paused": self.speed == "Paused", "tick": self.tick}

    def call(self, tool, arguments):
        self.calls.append((tool, arguments))
        if tool == game.LOAD_TOOL:
            self.empty_lists_left = self.empty_lists_after_load
            self.write_colony_state()
            return {"success": True, "state": self.state()}
        if tool == run_game.PAUSE_TOOL:
            return {"success": True, "state": self.state()}
        if tool == run_game.UPDATE_MOD_SETTINGS_TOOL:
            self.pawn_minds_play = arguments["values"].get("PawnMindsPlay", self.pawn_minds_play)
            self.most_calls_per_day = arguments["values"].get("MostCallsPerDay", self.most_calls_per_day)
            return {"success": True, **mod_settings_reply(self.pawn_minds_play, self.most_calls_per_day)}
        if tool == run_game.GET_MOD_SETTINGS_TOOL:
            return mod_settings_reply(self.pawn_minds_play, self.most_calls_per_day)
        if tool == run_game.UI_STATE_TOOL:
            return {
                "success": True,
                "windowsForcePause": bool(self.windows),
                "windows": [
                    {"type": window_type, "forcePause": True, "closeOnCancel": window_type not in self.windows_closed_only_by_a_button}
                    for window_type in self.windows
                ],
            }
        if tool == game.UI_LAYOUT_TOOL:
            return {
                "success": True,
                "surfaces": [{"type": window_type, "elements": self.buttons_of(window_type)} for window_type in self.windows],
            }
        if tool == run_game.CLICK_UI_TARGET_TOOL:
            pressed_window, button = next(
                (window_type, button)
                for window_type in self.windows
                for button in self.buttons_of(window_type)
                if button["targetId"] == arguments["targetId"]
            )
            if button.get("keepsTheWindowOpen"):
                return {"success": True}
            self.windows.remove(pressed_window)
            if button["targetId"] == "faction-and-base":
                self.windows.append(NAMING_DIALOG)
            if pressed_window == NAMING_DIALOG:
                self.colony_named = True
            return {"success": True}
        if tool == run_game.EXECUTE_DEBUG_ACTION_TOOL and arguments == {"path": run_game.NAMING_OPTIONS_DEBUG_ACTION}:
            self.windows.append(NAMING_OPTIONS)
            return {"success": True}
        if tool == run_game.CLOSE_WINDOW_TOOL and arguments["windowType"] in self.windows_closed_only_by_a_button:
            return {"success": False, "error": "the window cannot be closed"}
        if tool == run_game.CLOSE_WINDOW_TOOL:
            self.windows.remove(arguments["windowType"])
            return {"success": True}
        if tool == game.PLAY_FOR_TOOL:
            self.pass_one_chunk()
            return {"success": True, "state": self.state()}
        if tool == run_game.SET_TIME_SPEED_TOOL:
            self.speed = arguments["speed"]
            return {"success": True, "state": self.state()}
        if tool == game.LIST_COLONISTS_TOOL and getattr(self, "empty_lists_left", 0) > 0:
            self.empty_lists_left -= 1
            return json.loads(json.dumps(RECORDED_LIST_COLONISTS_NONE))
        if tool == game.LIST_COLONISTS_TOOL:
            reply = json.loads(json.dumps(RECORDED_LIST_COLONISTS_ONE_ALIVE if self.alive() else RECORDED_LIST_COLONISTS_NONE))
            reply["state"] = self.state()
            return reply
        if tool == game.PAWN_STATUS_TOOL:
            return RECORDED_PAWN_STATUS if self.alive() else {"pawns": [], "success": True}
        if tool == run_game.MAP_SUMMARY_TOOL:
            return MAP_SUMMARY
        if tool == run_game.LIST_BUILDINGS_TOOL:
            return BUILDINGS_FIRST_PAGE if arguments.get("offset", 0) == 0 else BUILDINGS_LAST_PAGE
        if tool == run_game.SAVE_TOOL:
            self.saves.append(arguments["saveName"])
            return {"success": True}
        if tool == run_game.CELLS_INFO_TOOL:
            return {
                "state": {
                    "automationReady": True,
                    "visualReady": True,
                    "longEventPending": False,
                    "playable": True,
                    "paused": self.speed == "Paused",
                }
            }
        raise AssertionError("the driver called an unexpected tool: " + tool)

    def pass_one_chunk(self):
        with open(self.paths.minds_log, "a") as log_file:
            for index in range(self.calls_per_chunk):
                log_file.write(mind_log_line(self.tick + index) + "\n")
        with open(self.paths.game_log, "a") as game_log_file:
            for line in self.game_log_lines_per_chunk:
                game_log_file.write(line + "\n")
        if not self.windows:
            self.tick += self.ticks_per_chunk
        if not self.colony_named and self.tick >= NAMING_DIALOG_OPENS_AT_TICK and NAMING_DIALOG not in self.windows:
            self.windows.append(NAMING_DIALOG)
        self.write_colony_state()

    def write_colony_state(self):
        if self.colony_state is None:
            return
        state = self.colony_state(self.tick) if callable(self.colony_state) else self.colony_state
        with open(self.paths.state_file, "w") as state_file:
            json.dump(state, state_file)

    def sleep(self, seconds):
        if self.speed != "Paused":
            self.pass_one_chunk()

    def tools_called(self, tool):
        return [arguments for called, arguments in self.calls if called == tool]


def make_plan(**changes):
    values = {
        "run_id": "test",
        "save_name": "starting-save",
        "pawn_minds_on": False,
        "days": 2,
        "speed": "Normal",
        "call_cap": None,
        "hands_off": False,
    }
    values.update(changes)
    return run_game.RunPlan(**values)


@pytest.fixture
def paths(tmp_path, monkeypatch):
    monkeypatch.setenv("GAME_FORCE_LOAD", "1")
    monkeypatch.setattr(game, "LOAD_PERMISSION_FILE", str(tmp_path / ".allow-load"))
    minds_log = tmp_path / "minds.jsonl"
    minds_log.write_text(mind_log_line(1000) + "\n")
    prefs = tmp_path / "Prefs.xml"
    prefs.write_text(f"<PrefsData>\n  {run_game.AUTOMATIC_PAUSE_OFF}\n</PrefsData>")
    return run_game.RunPaths(
        run_folder=str(tmp_path / "runs" / "test"),
        minds_log=str(minds_log),
        state_file=str(tmp_path / "state.json"),
        game_log=str(tmp_path / "Player.log"),
        model_settings=str(tmp_path / ".colony-agents.conf"),
        prefs=str(prefs),
    )


def read_day_lines(paths):
    with open(os.path.join(paths.run_folder, "days.jsonl")) as days_file:
        return [json.loads(line) for line in days_file]


def read_run_mind_lines(paths):
    with open(os.path.join(paths.run_folder, "minds.jsonl")) as minds_file:
        return [json.loads(line) for line in minds_file]


def test_the_run_folder_keeps_only_this_run_s_mind_lines_each_with_its_day(paths):
    fake = FakeGame(paths, start_tick=59000, calls_per_chunk=1)
    run_game.run_game(fake.call, make_plan(), paths)
    lines = read_run_mind_lines(paths)
    assert [(line["day"], line["tick"]) for line in lines] == [(1, 59000), (2, 84000), (2, 109000)]
    assert all(line["result"] == "Done" for line in lines)


def test_a_vanilla_run_writes_one_line_and_one_save_per_day_and_stops_at_the_day_limit(paths):
    fake = FakeGame(paths)
    stop = run_game.run_game(fake.call, make_plan(), paths)
    lines = read_day_lines(paths)
    assert stop.kind is run_game.StopKind.DAY_LIMIT
    assert [line["day"] for line in lines] == [1, 2]
    assert fake.saves == ["run-test-day-1", "run-test-day-2"]
    assert lines[-1]["stopKind"] == "day_limit"
    assert lines[-1]["stoppedBecause"] == stop.because
    assert lines[0]["modelCalls"] == 0
    assert fake.tools_called(run_game.UPDATE_MOD_SETTINGS_TOOL)[0]["values"] == {"PawnMindsPlay": False}
    assert fake.tools_called(run_game.CLICK_UI_TARGET_TOOL) == SETUP_CLICKS


GATE_RUN_NULL_REFERENCE_LINES = (
    "2026-12-04 09:31:07.412 ERROR [Verse] System.NullReferenceException: Object reference not set to an instance of an object. [Ref 8BCAB1F1]",
    "    at ColonyAgents.Game.MindReader.Thoughts(Pawn pawn) in ColonyAgents.Game.dll:token 0x6000085+0xb",
    "2026-12-04 09:31:07.530  INFO [Verse] [ColonyAgents] Shad: eat -> Done: eating packaged survival meal",
)


def test_each_day_line_counts_the_game_s_error_lines_and_shows_the_first(paths, tmp_path):
    (tmp_path / "Player.log").write_text("2026-12-04 08:57:00.000 ERROR [Verse] an error from before the run\n")
    fake = FakeGame(paths, game_log_lines_per_chunk=GATE_RUN_NULL_REFERENCE_LINES)
    run_game.run_game(fake.call, make_plan(), paths)
    lines = read_day_lines(paths)
    assert [line["gameErrors"] for line in lines] == [3, 2]
    assert lines[0]["firstGameError"].startswith("System.NullReferenceException")


def test_a_day_with_no_game_errors_says_none(paths):
    run_game.run_game(FakeGame(paths).call, make_plan(), paths)
    lines = read_day_lines(paths)
    assert [(line["gameErrors"], line["firstGameError"]) for line in lines] == [(0, None), (0, None)]


def test_each_day_line_takes_usable_meals_from_the_state_file(paths, tmp_path):
    run_game.run_game(FakeGame(paths, colony_state=state_with_meals(9)).call, make_plan(), paths)
    assert [line["usableMeals"] for line in read_day_lines(paths)] == [9, 9]


def test_each_day_line_has_no_meal_count_without_a_state_file(paths):
    run_game.run_game(FakeGame(paths).call, make_plan(), paths)
    assert [line["usableMeals"] for line in read_day_lines(paths)] == [None, None]


def test_the_driver_loads_the_save_once_and_never_again(paths):
    fake = FakeGame(paths, death_tick=100000)
    run_game.run_game(fake.call, make_plan(days=5), paths)
    loads = fake.tools_called(game.LOAD_TOOL)
    assert len(loads) == 1
    assert loads[0]["saveName"] == "starting-save"


def test_the_load_waits_until_the_game_is_drawing_frames_and_leaves_it_paused(paths):
    fake = FakeGame(paths)
    run_game.run_game(fake.call, make_plan(), paths)
    load = fake.tools_called(game.LOAD_TOOL)[0]
    assert load["readiness"] == "visual"
    assert load["pauseIfNeeded"] is True


def test_the_driver_waits_for_the_colonist_to_appear_after_a_load(paths, monkeypatch):
    monkeypatch.setattr(run_game.time, "sleep", lambda seconds: None)
    fake = FakeGame(paths, empty_lists_after_load=4)
    stop = run_game.run_game(fake.call, make_plan(), paths)
    assert stop.kind is run_game.StopKind.DAY_LIMIT
    assert [line["alive"] for line in read_day_lines(paths)] == [True, True]


def test_the_driver_does_not_pause_until_the_colonist_has_appeared_after_a_load(paths, monkeypatch):
    monkeypatch.setattr(run_game.time, "sleep", lambda seconds: None)
    fake = FakeGame(paths, empty_lists_after_load=4)
    run_game.run_game(fake.call, make_plan(), paths)
    tools_in_order = [tool for tool, arguments in fake.calls]
    after_load = tools_in_order[tools_in_order.index(game.LOAD_TOOL) + 1:]
    first_pause = after_load.index(run_game.PAUSE_TOOL)
    assert after_load[:first_pause] == [game.LIST_COLONISTS_TOOL] * 5


def test_the_driver_gives_up_when_no_colonist_appears_after_a_load(paths, monkeypatch):
    monkeypatch.setattr(run_game.time, "sleep", lambda seconds: None)
    fake = FakeGame(paths, empty_lists_after_load=10**6)
    with pytest.raises(SystemExit, match="no colonist appeared"):
        run_game.run_game(fake.call, make_plan(), paths)
    assert fake.tools_called(game.PLAY_FOR_TOOL) == []


def test_the_run_stops_and_saves_when_the_colonist_dies(paths):
    fake = FakeGame(paths, death_tick=100000)
    stop = run_game.run_game(fake.call, make_plan(days=5), paths)
    lines = read_day_lines(paths)
    assert stop.kind is run_game.StopKind.ALL_DEAD
    assert [(line["day"], line["alive"]) for line in lines] == [(1, True), (2, False)]
    assert fake.saves == ["run-test-day-1", "run-test-day-2"]


def read_verdict(paths):
    with open(os.path.join(paths.run_folder, "verdict.json")) as verdict_file:
        return json.load(verdict_file)


def test_a_full_run_with_enough_meals_ends_with_a_pass(paths, tmp_path, capsys):
    run_game.run_game(FakeGame(paths, colony_state=state_with_meals(9)).call, make_plan(), paths)
    verdict = read_verdict(paths)
    assert (verdict["passed"], verdict["failures"], verdict["stopKind"]) == (True, [], "day_limit")
    assert "PASS" in capsys.readouterr().out


def test_the_verdict_records_the_save_settings_model_and_revision_of_the_run(paths, tmp_path):
    (tmp_path / ".colony-agents.conf").write_text("baseUrl=https://api.z.ai/api/paas/v4/\napiKey=secret-key-123\nmodel=glm-4.6\n")
    run_game.run_game(FakeGame(paths).call, make_plan(save_name="starting-save-3", speed="Fast", call_cap=40), paths)
    what_ran = read_verdict(paths)["run"]
    assert what_ran["save"] == "starting-save-3"
    assert (what_ran["speed"], what_ran["days"], what_ran["handsOff"]) == ("Fast", 2, False)
    assert what_ran["modSettings"] == {"PawnMindsPlay": False, "MostCallsPerDay": 40}
    assert what_ran["model"] == "glm-4.6"
    assert what_ran["modelService"] == "https://api.z.ai/api/paas/v4/"
    head = subprocess.run(["git", "rev-parse", "HEAD"], cwd=game.PROJECT_FOLDER, capture_output=True, text=True).stdout.strip()
    assert what_ran["revision"] == head
    assert what_ran["uncommittedChanges"] in (True, False)
    assert "secret-key-123" not in (tmp_path / "runs" / "test" / "verdict.json").read_text()


def test_a_run_without_a_model_file_records_no_model(paths):
    run_game.run_game(FakeGame(paths).call, make_plan(), paths)
    assert read_verdict(paths)["run"]["model"] is None


def test_a_run_where_the_colonist_dies_ends_with_a_fail_naming_them(paths, tmp_path, capsys):
    run_game.run_game(FakeGame(paths, death_tick=100000, colony_state=state_with_meals(9)).call, make_plan(days=5), paths)
    verdict = read_verdict(paths)
    assert verdict["passed"] is False
    assert any("Snorton" in failure for failure in verdict["failures"])
    assert "FAIL" in capsys.readouterr().out


def test_a_pawn_minds_run_stops_when_the_call_cap_trips_and_counts_only_new_log_lines(paths):
    fake = FakeGame(paths, ticks_per_chunk=1500, calls_per_chunk=2)
    stop = run_game.run_game(fake.call, make_plan(pawn_minds_on=True, call_cap=5, days=5), paths)
    lines = read_day_lines(paths)
    assert stop.kind is run_game.StopKind.CALL_CAP
    assert lines[-1]["modelCalls"] == 6
    assert fake.tools_called(run_game.UPDATE_MOD_SETTINGS_TOOL)[0]["values"] == {
        "PawnMindsPlay": True,
        "MostCallsPerDay": 5,
    }


def game_after_command_line(paths, monkeypatch, words):
    monkeypatch.setattr(sys, "argv", ["run_game.py", "--id", "test", *words])
    monkeypatch.setattr(run_game, "run_paths", lambda run_id: paths)
    fake = FakeGame(paths)
    monkeypatch.setattr(game, "call_game_tool_json", fake.call)
    run_game.main()
    return fake


def test_a_stalled_run_stops_with_the_game_flags_in_the_reason(paths):
    fake = FakeGame(paths, ticks_per_chunk=0)
    stop = run_game.run_game(fake.call, make_plan(days=5), paths)
    assert stop.kind is run_game.StopKind.TIME_STOPPED
    assert "longEventPending=False" in stop.because
    assert "visualReady=True" in stop.because
    assert "pausing windows: none" in stop.because
    assert read_day_lines(paths)[-1]["stopKind"] == "time_stopped"


def test_the_driver_refuses_to_write_over_an_earlier_run(paths):
    os.makedirs(paths.run_folder)
    with open(os.path.join(paths.run_folder, "days.jsonl"), "w") as days_file:
        days_file.write("{}\n")
    fake = FakeGame(paths)
    with pytest.raises(SystemExit):
        run_game.run_game(fake.call, make_plan(), paths)
    assert fake.calls == []


def test_a_refused_load_stops_before_anything_else_runs(paths, monkeypatch):
    monkeypatch.delenv("GAME_FORCE_LOAD")
    fake = FakeGame(paths)
    with pytest.raises(SystemExit) as stopped:
        run_game.run_game(fake.call, make_plan(), paths)
    assert "Snorton is alive" in str(stopped.value)
    assert fake.tools_called(game.LOAD_TOOL) == []


def test_the_load_permission_file_lets_the_runner_load_once_and_is_used_up(paths, monkeypatch, tmp_path):
    monkeypatch.delenv("GAME_FORCE_LOAD")
    permission_file = tmp_path / ".allow-load"
    permission_file.write_text("")
    fake = FakeGame(paths)
    run_game.run_game(fake.call, make_plan(), paths)
    assert len(fake.tools_called(game.LOAD_TOOL)) == 1
    assert not permission_file.exists()


def hands_off_game(paths, monkeypatch, **fake_settings):
    fake = FakeGame(paths, **fake_settings)
    monkeypatch.setattr(run_game.time, "sleep", fake.sleep)
    return fake


def test_a_hands_off_run_sets_the_speed_once_never_plays_or_closes_and_clicks_only_to_name_the_colony(paths, monkeypatch, tmp_path):
    fake = hands_off_game(paths, monkeypatch, colony_state=state_with_meals(9))
    stop = run_game.run_game(fake.call, make_plan(hands_off=True, speed="Fast"), paths)
    assert stop.kind is run_game.StopKind.DAY_LIMIT
    assert fake.tools_called(run_game.SET_TIME_SPEED_TOOL) == [{"speed": "Fast"}]
    assert fake.tools_called(game.PLAY_FOR_TOOL) == []
    assert fake.tools_called(run_game.CLOSE_WINDOW_TOOL) == []
    assert fake.tools_called(run_game.CLICK_UI_TARGET_TOOL) == SETUP_CLICKS
    verdict = read_verdict(paths)
    assert (verdict["passed"], verdict["failures"], verdict["interventions"]) == (True, [], [])


def test_after_setup_a_hands_off_run_sends_only_reads_and_daily_saves(paths, monkeypatch):
    fake = hands_off_game(paths, monkeypatch)
    run_game.run_game(fake.call, make_plan(hands_off=True), paths)
    tools_in_order = [tool for tool, arguments in fake.calls]
    after_setup = tools_in_order[tools_in_order.index(run_game.SET_TIME_SPEED_TOOL) + 1:]
    assert set(after_setup) <= run_game.READ_TOOLS | {run_game.SAVE_TOOL}


def test_each_hands_off_day_line_records_its_save_as_outside_input(paths, monkeypatch):
    fake = hands_off_game(paths, monkeypatch)
    run_game.run_game(fake.call, make_plan(hands_off=True), paths)
    saves_in_day_lines = [
        [entry["arguments"]["saveName"] for entry in line["outsideInput"] if entry["tool"] == run_game.SAVE_TOOL]
        for line in read_day_lines(paths)
    ]
    assert saves_in_day_lines == [["run-test-day-1"], ["run-test-day-2"]]
    assert fake.saves == ["run-test-day-1", "run-test-day-2"]


def test_a_hands_off_run_past_day_four_never_meets_the_naming_dialog(paths, monkeypatch):
    fake = hands_off_game(paths, monkeypatch, colony_state=state_with_meals(9))
    stop = run_game.run_game(fake.call, make_plan(hands_off=True, days=6), paths)
    assert stop.kind is run_game.StopKind.DAY_LIMIT
    assert fake.tick > NAMING_DIALOG_OPENS_AT_TICK
    assert fake.windows == []
    verdict = read_verdict(paths)
    assert (verdict["passed"], verdict["interventions"]) == (True, [])


def test_a_stray_input_in_a_hands_off_run_is_refused_recorded_and_fails_the_verdict(paths, monkeypatch, tmp_path):
    fake = hands_off_game(paths, monkeypatch, colony_state=state_with_meals(9))
    wait_one_chunk = run_game.wait_one_chunk
    press = {"key": "H", "ctrl": True, "shift": True}

    def press_the_action_hotkey_then_wait(call_tool, plan):
        call_tool("rimworld_rimworld_press_key", press)
        wait_one_chunk(call_tool, plan)

    monkeypatch.setattr(run_game, "wait_one_chunk", press_the_action_hotkey_then_wait)
    run_game.run_game(fake.call, make_plan(hands_off=True), paths)
    verdict = read_verdict(paths)
    assert fake.tools_called("rimworld_rimworld_press_key") == []
    assert verdict["passed"] is False
    assert verdict["interventions"][0] == {"tool": "rimworld_rimworld_press_key", "arguments": press, "day": 1}
    assert {intervention["day"] for intervention in verdict["interventions"]} == {1, 2}
    assert len(verdict["failures"]) == len(verdict["interventions"])


def test_a_hands_off_run_stops_before_loading_while_the_game_pauses_itself_for_threat_letters(paths, monkeypatch):
    with open(paths.prefs, "w") as prefs_file:
        prefs_file.write("<PrefsData>\n  <automaticPauseMode>MajorThreat</automaticPauseMode>\n</PrefsData>")
    fake = hands_off_game(paths, monkeypatch, colony_state=state_with_meals(9))
    with pytest.raises(SystemExit, match="Automatic pause") as stopped:
        run_game.run_game(fake.call, make_plan(hands_off=True), paths)
    assert paths.prefs in str(stopped.value)
    assert fake.calls == []
    run_game.run_game(fake.call, make_plan(), paths)
    assert fake.tools_called(game.LOAD_TOOL)


def test_a_run_without_hands_off_never_sets_the_speed_or_records_outside_input(paths, tmp_path):
    fake = FakeGame(paths, colony_state=state_with_meals(9))
    run_game.run_game(fake.call, make_plan(), paths)
    assert fake.tools_called(run_game.SET_TIME_SPEED_TOOL) == []
    assert all("outsideInput" not in line for line in read_day_lines(paths))
    verdict = read_verdict(paths)
    assert (verdict["passed"], verdict["failures"], verdict["interventions"]) == (True, [], [])


def test_the_command_line_turns_on_hands_off(paths, monkeypatch):
    monkeypatch.setattr(sys, "argv", ["run_game.py", "--id", "test", "--hands-off"])
    monkeypatch.setattr(run_game, "run_paths", lambda run_id: paths)
    fake = hands_off_game(paths, monkeypatch)
    monkeypatch.setattr(game, "call_game_tool_json", fake.call)
    run_game.main()
    assert fake.tools_called(game.PLAY_FOR_TOOL) == []
    assert len(fake.tools_called(run_game.SET_TIME_SPEED_TOOL)) == 1


def condition(name="Snorton", downed=False, drafted=False, mental_state="", untended_wounds=0):
    return {"name": name, "downed": downed, "drafted": drafted, "mentalState": mental_state, "untendedWounds": untended_wounds}


def scenario_state(active_threats=0, burning_cells=0, colonists=None):
    return {
        "tick": 2500,
        "usableMeals": 3,
        "activeThreats": active_threats,
        "burningCells": burning_cells,
        "colonists": [condition()] if colonists is None else colonists,
    }


def test_a_colony_with_no_threat_and_every_colonist_well_and_at_work_passes_the_scenario_rule():
    assert run_game.scenario_failures(["Snorton"], scenario_state()) == []


def test_the_scenario_rule_counts_the_hostiles_and_the_burning_cells_left():
    assert run_game.scenario_failures(["Snorton"], scenario_state(active_threats=1, burning_cells=4)) == [
        "1 hostile still threatens the colony",
        "4 cells still burn",
    ]
    assert run_game.scenario_failures(["Snorton"], scenario_state(active_threats=3, burning_cells=1)) == [
        "3 hostiles still threaten the colony",
        "1 cell still burns",
    ]


def test_the_scenario_rule_names_a_starting_colonist_missing_from_the_home_map():
    state = scenario_state(colonists=[condition("Ann")])
    assert run_game.scenario_failures(["Ann", "Snorton"], state) == ["Snorton is not among the colonists on the home map"]


@pytest.mark.parametrize("downed", (False, True))
@pytest.mark.parametrize("drafted", (False, True))
@pytest.mark.parametrize("mental_state", ("", "sad wandering"))
@pytest.mark.parametrize("untended_wounds", (0, 1, 3))
def test_the_scenario_rule_names_each_way_a_colonist_is_not_back_at_work(downed, drafted, mental_state, untended_wounds):
    state = scenario_state(colonists=[condition("Ann", downed, drafted, mental_state, untended_wounds), condition("Pete")])
    failures = run_game.scenario_failures(["Ann", "Pete"], state)
    expected = {
        "Ann has 1 untended wound": untended_wounds == 1,
        "Ann has 3 untended wounds": untended_wounds == 3,
        "Ann is downed": downed,
        "Ann is still drafted": drafted,
        "Ann is in a mental state: sad wandering": bool(mental_state),
    }
    assert failures == [failure for failure, applies in expected.items() if applies]


def test_a_raid_save_needs_a_hostile_threat_and_a_fire_save_needs_a_burning_cell_at_the_start():
    assert run_game.threat_missing_at_start(run_game.Scenario.RAID, scenario_state(active_threats=2)) is None
    assert run_game.threat_missing_at_start(run_game.Scenario.FIRE, scenario_state(burning_cells=5)) is None
    assert "no raid" in run_game.threat_missing_at_start(run_game.Scenario.RAID, scenario_state(burning_cells=5))
    assert "no fire" in run_game.threat_missing_at_start(run_game.Scenario.FIRE, scenario_state(active_threats=2))


def fire_put_out_at(tick_put_out, start_tick=444):
    return lambda tick: scenario_state(burning_cells=6 if tick < start_tick + tick_put_out else 0)


def test_a_fire_scenario_ends_with_a_pass_once_the_fire_is_out(paths):
    fake = FakeGame(paths, ticks_per_chunk=1000, colony_state=fire_put_out_at(4000))
    stop = run_game.run_game(fake.call, make_plan(scenario=run_game.Scenario.FIRE, pawn_minds_on=True), paths)
    verdict = read_verdict(paths)
    assert stop.kind is run_game.StopKind.SCENARIO_HANDLED
    assert (verdict["passed"], verdict["failures"], verdict["run"]["scenario"]) == (True, [], "fire")
    assert fake.tick == 444 + 4000


def test_a_fire_still_burning_at_the_scenario_s_time_limit_fails_naming_the_cells_and_the_limit(paths):
    fake = FakeGame(paths, ticks_per_chunk=1000, colony_state=fire_put_out_at(run_game.TICKS_PER_DAY))
    stop = run_game.run_game(fake.call, make_plan(scenario=run_game.Scenario.FIRE, pawn_minds_on=True), paths)
    verdict = read_verdict(paths)
    assert stop.kind is run_game.StopKind.SCENARIO_TIME_LIMIT
    assert 3 * run_game.TICKS_PER_HOUR <= fake.tick - 444 < 3 * run_game.TICKS_PER_HOUR + 1000
    assert verdict["passed"] is False
    assert "3 in-game hours" in verdict["failures"][0]
    assert verdict["failures"][1:] == ["6 cells still burn"]


def test_a_raid_scenario_fails_while_a_colonist_lies_downed_and_untended_after_the_raiders_die(paths):
    def raid_then_a_downed_colonist(tick):
        if tick < 2444:
            return scenario_state(active_threats=2)
        return scenario_state(colonists=[condition(downed=True, untended_wounds=2)])

    fake = FakeGame(paths, ticks_per_chunk=12000, colony_state=raid_then_a_downed_colonist)
    stop = run_game.run_game(fake.call, make_plan(scenario=run_game.Scenario.RAID, pawn_minds_on=True), paths)
    verdict = read_verdict(paths)
    assert stop.kind is run_game.StopKind.SCENARIO_TIME_LIMIT
    assert verdict["failures"][1:] == ["Snorton has 2 untended wounds", "Snorton is downed"]


def test_a_save_without_its_threat_stops_the_scenario_before_the_minds_turn_on(paths):
    fake = FakeGame(paths, colony_state=scenario_state(active_threats=0))
    with pytest.raises(SystemExit, match="cannot start the raid scenario: no hostile threatens"):
        run_game.run_game(fake.call, make_plan(scenario=run_game.Scenario.RAID, pawn_minds_on=True), paths)
    assert fake.tools_called(run_game.UPDATE_MOD_SETTINGS_TOOL) == []


def test_a_scenario_stops_when_the_loaded_game_writes_no_state_file(paths, monkeypatch, tmp_path):
    (tmp_path / "state.json").write_text(json.dumps(scenario_state(burning_cells=5)))
    monkeypatch.setattr(run_game, "SECONDS_TO_WAIT_FOR_STATE_FILE_AFTER_LOAD", 1)
    monkeypatch.setattr(run_game.time, "sleep", lambda seconds: None)
    with pytest.raises(SystemExit, match="wrote no state file"):
        run_game.run_game(FakeGame(paths).call, make_plan(scenario=run_game.Scenario.FIRE), paths)


def test_the_command_line_picks_the_scenario():
    assert run_game.parse_command_line(["--scenario", "raid"]).scenario == "raid"
    assert run_game.parse_command_line([]).scenario is None
    with pytest.raises(SystemExit):
        run_game.parse_command_line(["--scenario", "flood"])


def hunger_samples(*hungers_by_tick):
    return [(tick, hungers) for tick, hungers in hungers_by_tick]


def test_an_urgent_hunger_stretch_runs_from_the_first_hungry_sample_to_the_last_in_a_row():
    samples = hunger_samples(
        (0, {"Ann": "Fed"}),
        (2500, {"Ann": "UrgentlyHungry"}),
        (5000, {"Ann": "Starving"}),
        (7500, {"Ann": "Fed"}),
        (10000, {"Ann": "UrgentlyHungry"}),
    )
    assert run_game.longest_urgent_hunger_ticks(samples) == {"Ann": 2500}


def test_a_colonist_missing_from_a_sample_ends_their_hunger_stretch():
    samples = hunger_samples((0, {"Ann": "UrgentlyHungry"}), (2500, {}), (5000, {"Ann": "UrgentlyHungry"}))
    assert run_game.longest_urgent_hunger_ticks(samples) == {"Ann": 0}


def test_hunger_stretches_never_exceed_the_span_of_the_samples():
    chooser = random.Random(52)
    for _ in range(300):
        ticks = sorted(chooser.sample(range(0, 200000, 250), chooser.randint(1, 30)))
        samples = [(tick, {name: chooser.choice(("Fed", "Hungry", "UrgentlyHungry", "Starving", "")) for name in ("Ann", "Bo") if chooser.random() < 0.9}) for tick in ticks]
        for stretch in run_game.longest_urgent_hunger_ticks(samples).values():
            assert 0 <= stretch <= ticks[-1] - ticks[0]


def fed_colony_state(hunger="Fed", deaths=(), roofed_bedrooms=1, crops_sown=40, meal_bills=1):
    return {
        "tick": 300000,
        "usableMeals": 4,
        "colonists": [{**condition("Ann"), "hunger": hunger}, {**condition("Bo"), "hunger": "Fed"}],
        "roofedBedrooms": roofed_bedrooms,
        "cropsSown": crops_sown,
        "mealBills": meal_bills,
        "deaths": list(deaths),
    }


SCHEDULE_CHANGED = {"action": "set_schedule Ann recreation 19 20", "result": "Done: your schedule now has recreation 19-20"}


def goal_failures_for(goal, colony_state=None, living_names=("Ann", "Bo"), usable_meals=4, records=(SCHEDULE_CHANGED,), samples=(), stopped_early_because=None):
    return run_game.goal_failures(goal, ["Ann", "Bo"], list(living_names), fed_colony_state() if colony_state is None else colony_state, usable_meals, list(records), list(samples), stopped_early_because)


def test_a_fed_colony_whose_minds_changed_a_schedule_passes_the_feeding_goal():
    assert goal_failures_for(run_game.Goal.FEED_THE_COLONY) == []


def test_the_feeding_goal_names_a_death_a_long_hunger_no_meals_and_no_work_change():
    long_hunger = hunger_samples((0, {"Ann": "UrgentlyHungry", "Bo": "Fed"}), (10000, {"Ann": "Starving", "Bo": "Fed"}))
    refused_change = {"action": "set_work_priority Cooking 1", "result": "Refused: you cannot cook"}
    failures = goal_failures_for(run_game.Goal.FEED_THE_COLONY, living_names=("Ann",), usable_meals=0, records=(refused_change,), samples=long_hunger)
    assert failures == [
        "Bo is not among the living colonists",
        "Ann stayed urgently hungry or starving for 4.0 in-game hours, more than 3",
        "the colony holds no usable meals",
        "no mind changed a work priority or a schedule",
    ]


def test_a_colony_with_a_roofed_bedroom_a_sown_crop_and_a_meal_bill_passes_the_settling_goal():
    assert goal_failures_for(run_game.Goal.SETTLE_IN) == []


def test_the_settling_goal_names_each_missing_piece():
    state = fed_colony_state(roofed_bedrooms=0, crops_sown=0, meal_bills=0)
    assert goal_failures_for(run_game.Goal.SETTLE_IN, colony_state=state) == [
        "the colony has no roofed bedroom",
        "no crop is sown in a growing zone",
        "no cooking bench holds a meal bill",
    ]


def test_the_year_fails_on_a_death_of_the_cold_or_of_hunger_and_lets_other_deaths_pass():
    deaths = [{"name": "Ann", "cause": "cold"}, {"name": "Bo", "cause": "hunger"}, {"name": "Cal", "cause": "other"}, {"name": "Dee", "cause": "heat"}]
    assert goal_failures_for(run_game.Goal.SURVIVE_THE_YEAR, colony_state=fed_colony_state(deaths=deaths), living_names=()) == ["Ann died of the cold", "Bo died of hunger"]


@pytest.mark.parametrize("goal", [run_game.Goal.FEED_THE_COLONY, run_game.Goal.SETTLE_IN, run_game.Goal.SURVIVE_THE_YEAR])
def test_a_goal_fails_on_a_state_file_from_an_older_mod_build_and_names_what_it_lacks(goal):
    older = {"tick": 300000, "usableMeals": 4, "colonists": [condition("Ann"), condition("Bo")]}
    failures = goal_failures_for(goal, colony_state=older)
    assert any("older mod build" in failure for failure in failures), failures


def test_every_goal_but_the_gate_names_a_run_that_stopped_early():
    for goal in (run_game.Goal.FEED_THE_COLONY, run_game.Goal.SETTLE_IN, run_game.Goal.SURVIVE_THE_YEAR):
        assert goal_failures_for(goal, stopped_early_because="time stopped passing")[0] == "the run stopped before the last day ended: time stopped passing"


def test_the_default_goal_is_the_gate_and_a_goal_can_be_named():
    assert run_game.parse_command_line([]).goal == "stay-alive-and-fed"
    assert run_game.parse_command_line(["--goal", "survive-the-year"]).goal == "survive-the-year"


def test_a_settling_run_ends_with_the_goal_s_verdict_and_records_the_goal(paths):
    state = lambda tick: fed_colony_state(roofed_bedrooms=0 if tick < 50000 else 1)
    run_game.run_game(FakeGame(paths, colony_state=state).call, make_plan(goal=run_game.Goal.SETTLE_IN), paths)
    verdict = read_verdict(paths)
    assert (verdict["passed"], verdict["failures"], verdict["run"]["goal"]) == (True, [], "settle-in")
