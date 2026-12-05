import json
import os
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
            "needs": {"Beauty": 49, "Food": 79, "Mood": 52, "Rest": 98},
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


def test_day_and_goal_lines_are_not_counted_as_model_calls():
    records = [
        json.loads(mind_log_line(61000, 1000, 50)),
        {"tick": 120000, "kind": "day", "dayEnded": 2, "line": "Day 2: quiet."},
        {"tick": 70000, "kind": "goal", "change": "set", "number": 1},
    ]
    assert run_game.model_usage_for_day(records, 2)["modelCalls"] == 1


def test_scorecard_line_from_recorded_replies():
    records = [json.loads(mind_log_line(1000)), json.loads(mind_log_line(2000, error="the call failed: timeout"))]
    line = run_game.scorecard_line(
        1,
        RECORDED_LIST_COLONISTS_ONE_ALIVE,
        RECORDED_PAWN_STATUS,
        MAP_SUMMARY,
        [BUILDINGS_FIRST_PAGE, BUILDINGS_LAST_PAGE],
        records,
        None,
        12,
    )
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
        "stoppedBecause": None,
    }


def write_state_file(path, usable_meals):
    path.write_text(json.dumps({"tick": 2500, "usableMeals": usable_meals, "medicine": 1, "silver": 0, "wood": 30, "steel": 5}))


def test_usable_meals_are_read_from_the_state_file(tmp_path):
    state_path = tmp_path / "state.json"
    write_state_file(state_path, 7)
    assert run_game.usable_meals_in_state_file(str(state_path)) == 7


def test_a_missing_state_file_gives_no_meal_count(tmp_path):
    assert run_game.usable_meals_in_state_file(str(tmp_path / "state.json")) is None


def test_a_state_file_from_an_older_mod_build_gives_no_meal_count(tmp_path):
    state_path = tmp_path / "state.json"
    state_path.write_text(json.dumps({"tick": 2500, "meals": 90}))
    assert run_game.usable_meals_in_state_file(str(state_path)) is None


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


def test_farm_progress_is_read_from_the_state_file(tmp_path):
    state_path = tmp_path / "state.json"
    state_path.write_text(json.dumps({"tick": 2500, "usableMeals": 3, "growingCells": 140, "cropsSown": 62}))
    assert run_game.farm_in_state_file(str(state_path)) == {"growingCells": 140, "cropsSown": 62}


def test_an_older_state_file_without_farm_counts_adds_nothing(tmp_path):
    state_path = tmp_path / "state.json"
    write_state_file(state_path, 7)
    assert run_game.farm_in_state_file(str(state_path)) == {}
    assert run_game.farm_in_state_file(str(tmp_path / "missing.json")) == {}


def test_scorecard_line_lists_the_wounds_of_a_downed_colonist():
    line = run_game.scorecard_line(3, RECORDED_LIST_COLONISTS_ONE_ALIVE, WOUNDED_PAWN_STATUS, MAP_SUMMARY, [], [], None, None)
    colonist = line["colonists"][0]
    assert colonist["downed"] is True
    assert colonist["food"] == 5
    assert colonist["wounds"] == ["Scratch (Left leg)", "Malnutrition"]


def test_scorecard_line_after_death_says_not_alive_and_why_it_stopped():
    line = run_game.scorecard_line(
        2, RECORDED_LIST_COLONISTS_NONE, {"pawns": [], "success": True}, MAP_SUMMARY, [], [], "every colonist died", None
    )
    assert line["alive"] is False
    assert line["colonists"] == []
    assert line["stoppedBecause"] == "every colonist died"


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
    line = run_game.scorecard_line(
        4, three_colonists(dead_names=("Shad", "Stanley")), RECORDED_PAWN_STATUS, MAP_SUMMARY, [], [], None, None
    )
    assert line["alive"] is True
    assert line["livingColonists"] == 1
    all_three = run_game.scorecard_line(4, three_colonists(), RECORDED_PAWN_STATUS, MAP_SUMMARY, [], [], None, None)
    assert all_three["livingColonists"] == 3
    none = run_game.scorecard_line(5, RECORDED_LIST_COLONISTS_NONE, {"pawns": []}, MAP_SUMMARY, [], [], "every colonist died", None)
    assert none["alive"] is False
    assert none["livingColonists"] == 0


def test_no_game_loaded_is_its_own_stop_not_a_death():
    main_menu = {"colonists": [], "state": {"hasCurrentGame": False}, "success": True}
    reason = run_game.stop_reason(main_menu, mod_settings_reply(False, 250), [], 1000, 5, 250, False, False, [0, 1000])
    assert reason == "no game is loaded"


def test_stop_when_the_colonist_dies():
    reason = run_game.stop_reason(
        RECORDED_LIST_COLONISTS_NONE, mod_settings_reply(False, 250), [], 90, 5, 250, False, False, [0, 90]
    )
    assert reason == "every colonist died"


def test_day_limit_passes_only_after_the_last_day_ends():
    assert run_game.day_limit_passed(5 * 60000 - 1, 5) is False
    assert run_game.day_limit_passed(5 * 60000, 5) is True


def test_stop_when_the_day_limit_passes():
    reason = run_game.stop_reason(
        RECORDED_LIST_COLONISTS_ONE_ALIVE, mod_settings_reply(False, 250), [], 300100, 5, 250, False, False, [298000, 300100]
    )
    assert reason == "the day limit passed: day 5 was the last day"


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


def test_stop_when_the_call_cap_trips_with_pawn_minds_on():
    records = [json.loads(mind_log_line(1000 + index)) for index in range(3)]
    reason = run_game.stop_reason(
        RECORDED_LIST_COLONISTS_ONE_ALIVE, mod_settings_reply(True, 3), records, 2000, 5, 3, False, True, [1000, 2000]
    )
    assert reason == "the call cap of 3 model calls on day 1 was reached (3 for each of 1 colonists)"


def test_the_call_cap_does_not_stop_a_run_with_only_the_overseer_on():
    records = [json.loads(mind_log_line(1000 + index)) for index in range(3)]
    reason = run_game.stop_reason(
        RECORDED_LIST_COLONISTS_ONE_ALIVE, mod_settings_reply(False, 3), records, 2000, 5, 3, True, False, [1000, 2000]
    )
    assert reason is None


def test_stop_message_for_three_colonists_names_the_total_and_the_share():
    records = [json.loads(mind_log_line(1000 + index)) for index in range(3)]
    reason = run_game.stop_reason(
        three_colonists(), mod_settings_reply(True, 1), records, 2000, 5, 1, False, True, [1000, 2000]
    )
    assert reason == "the call cap of 3 model calls on day 1 was reached (1 for each of 3 colonists)"


def test_stop_when_the_overseer_turned_itself_off_and_the_pawn_minds_stay_on():
    reason = run_game.stop_reason(
        RECORDED_LIST_COLONISTS_ONE_ALIVE,
        mod_settings_reply(True, 250),
        [],
        2000,
        5,
        250,
        True,
        True,
        [1000, 2000],
        overseer_stopped_because="the model file is missing",
    )
    assert "the overseer turned itself off" in reason
    assert "the model file is missing" in reason


def test_an_overseer_stop_in_a_run_that_wanted_it_off_does_not_stop_the_run():
    reason = run_game.stop_reason(
        RECORDED_LIST_COLONISTS_ONE_ALIVE,
        mod_settings_reply(False, 250),
        [],
        2000,
        5,
        250,
        False,
        False,
        [1000, 2000],
        overseer_stopped_because="the model file is missing",
    )
    assert reason is None


def test_the_state_file_says_why_the_overseer_stopped(tmp_path):
    state_path = tmp_path / "state.json"
    assert run_game.overseer_stop_reason_in_state_file(str(state_path)) is None
    state_path.write_text(json.dumps({"overseerStatus": "waiting", "overseerStopReason": ""}))
    assert run_game.overseer_stop_reason_in_state_file(str(state_path)) is None
    state_path.write_text(json.dumps({"overseerStatus": "stopped", "overseerStopReason": "the service refused the key (HTTP 401)"}))
    assert run_game.overseer_stop_reason_in_state_file(str(state_path)) == "the service refused the key (HTTP 401)"


def test_stop_when_the_pawn_minds_turned_themselves_off_and_the_overseer_stays_on():
    reason = run_game.stop_reason(
        RECORDED_LIST_COLONISTS_ONE_ALIVE, mod_settings_reply(False, 250), [], 2000, 5, 250, True, True, [1000, 2000]
    )
    assert "[ColonyAgents] AI minds turned off" in reason
    assert run_game.PLAYER_LOG_PATH in reason


def test_a_switch_that_was_never_wanted_on_does_not_stop_the_run():
    reason = run_game.stop_reason(
        RECORDED_LIST_COLONISTS_ONE_ALIVE, mod_settings_reply(False, 250), [], 2000, 5, 250, True, False, [1000, 2000]
    )
    assert reason is None


def test_stop_when_time_stops_passing():
    stalled = [5000, 5000, 5000, 5000]
    assert run_game.time_stopped(stalled) is True
    assert run_game.time_stopped([4000, 5000, 5000, 5000]) is False
    reason = run_game.stop_reason(
        RECORDED_LIST_COLONISTS_ONE_ALIVE, mod_settings_reply(False, 250), [], 5000, 5, 250, False, False, stalled
    )
    assert reason is not None and reason.startswith("time stopped passing")


def test_normal_and_fast_chunks_are_25_seconds():
    assert run_game.chunk_speed_and_length("Normal") == ("Normal", 25000)
    assert run_game.chunk_speed_and_length("Fast") == ("Fast", 25000)


def test_superfast_chunk_is_10_seconds_whatever_the_food():
    assert run_game.chunk_speed_and_length("Superfast") == ("Superfast", 10000)


def test_every_chunk_passes_the_wrapper_guards():
    for speed in run_game.SPEEDS:
        chosen_speed, duration_ms = run_game.chunk_speed_and_length(speed)
        assert game.long_run_refusal(game.PLAY_FOR_TOOL, {"durationMs": duration_ms}) is None
        assert game.fast_run_refusal(chosen_speed, duration_ms) is None


NAMING_DIALOG = "RimWorld.Dialog_NamePlayerFactionAndSettlement"


def test_a_naming_dialog_that_pauses_the_game_gets_its_ok_button_pressed(run_folders, capsys):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path, pausing_windows=[NAMING_DIALOG])
    reason = run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert reason == "the day limit passed: day 2 was the last day"
    assert fake.tools_called(run_game.CLICK_UI_TARGET_TOOL) == [{"targetId": "ok-of-" + NAMING_DIALOG}]
    assert fake.tools_called(run_game.CLOSE_WINDOW_TOOL) == []
    assert NAMING_DIALOG in capsys.readouterr().out


def test_a_naming_dialog_without_an_ok_button_is_closed(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path, pausing_windows=[NAMING_DIALOG])
    fake.window_buttons[NAMING_DIALOG] = []
    run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert fake.tools_called(run_game.CLOSE_WINDOW_TOOL) == [{"windowType": NAMING_DIALOG}]


def test_a_pausing_window_that_is_not_the_naming_dialog_is_closed_not_confirmed(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path, pausing_windows=["RimWorld.Dialog_Trade"])
    run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert fake.tools_called(run_game.CLICK_UI_TARGET_TOOL) == []
    assert fake.tools_called(run_game.CLOSE_WINDOW_TOOL) == [{"windowType": "RimWorld.Dialog_Trade"}]


def test_several_pausing_windows_are_all_closed(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path, pausing_windows=["RimWorld.Dialog_Trade", NAMING_DIALOG])
    reason = run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert reason == "the day limit passed: day 2 was the last day"
    assert fake.windows == []


CHOICE_DIALOG = "RimWorld.Dialog_NodeTreeWithFactionInfo"


def test_a_choice_dialog_that_cannot_be_closed_gets_postpone_pressed(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path, pausing_windows=[CHOICE_DIALOG])
    fake.window_buttons[CHOICE_DIALOG] = [
        {"label": "Accept", "actionable": True, "targetId": "accept"},
        {"label": "Reject", "actionable": True, "targetId": "reject"},
        {"label": "Postpone", "actionable": True, "targetId": "postpone"},
    ]
    fake.windows_closed_only_by_a_button.add(CHOICE_DIALOG)
    reason = run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert reason == "the day limit passed: day 2 was the last day"
    assert fake.tools_called(run_game.CLICK_UI_TARGET_TOOL) == [{"targetId": "postpone"}]


def test_no_window_means_no_close_calls(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path)
    run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert fake.tools_called(run_game.CLOSE_WINDOW_TOOL) == []


def test_ultrafast_is_not_a_choice():
    assert "Ultrafast" not in run_game.SPEEDS
    with pytest.raises(SystemExit):
        run_game.parse_command_line(["--speed", "Ultrafast"])


class FakeGame:
    def __init__(self, log_path, start_tick=444, ticks_per_chunk=25000, death_tick=None, calls_per_chunk=0, empty_lists_after_load=0, pausing_windows=(), game_log_lines_per_chunk=()):
        self.log_path = log_path
        self.game_log_lines_per_chunk = game_log_lines_per_chunk
        self.windows = list(pausing_windows)
        self.window_buttons = {}
        self.windows_closed_only_by_a_button = set()
        self.empty_lists_after_load = empty_lists_after_load
        self.tick = start_tick
        self.ticks_per_chunk = ticks_per_chunk
        self.death_tick = death_tick
        self.calls_per_chunk = calls_per_chunk
        self.overseer_plays = False
        self.no_strip = False
        self.pawn_minds_play = False
        self.most_calls_per_day = 250
        self.calls = []
        self.saves = []
        self.speed = "Paused"

    def buttons_of(self, window_type):
        return self.window_buttons.get(window_type, [{"label": "OK", "actionable": True, "targetId": "ok-of-" + window_type}])

    def alive(self):
        return self.death_tick is None or self.tick < self.death_tick

    def state(self):
        return {"hasCurrentGame": True, "paused": True, "tick": self.tick}

    def call(self, tool, arguments):
        self.calls.append((tool, arguments))
        if tool == game.LOAD_TOOL:
            self.empty_lists_left = self.empty_lists_after_load
            return {"success": True, "state": self.state()}
        if tool == "rimworld_rimworld_pause_game":
            return {"success": True, "state": self.state()}
        if tool == "rimworld_rimworld_update_mod_settings":
            self.pawn_minds_play = arguments["values"].get("PawnMindsPlay", self.pawn_minds_play)
            self.most_calls_per_day = arguments["values"].get("MostCallsPerDay", self.most_calls_per_day)
            return {"success": True, **mod_settings_reply(self.pawn_minds_play, self.most_calls_per_day)}
        if tool == "rimworld_rimworld_get_mod_settings":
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
        if tool == run_game.UI_LAYOUT_TOOL:
            strip_button = "Take control" if self.overseer_plays else "Play"
            strip = [] if self.no_strip else [
                {
                    "type": "ColonyAgents.Game.OverseerStrip",
                    "elements": [{"label": strip_button, "actionable": True, "targetId": "strip-button"}],
                }
            ]
            return {
                "success": True,
                "surfaces": strip + [{"type": window_type, "elements": self.buttons_of(window_type)} for window_type in self.windows],
            }
        if tool == run_game.CLICK_UI_TARGET_TOOL and arguments["targetId"] == "strip-button":
            self.overseer_plays = not self.overseer_plays
            return {"success": True}
        if tool == run_game.CLICK_UI_TARGET_TOOL:
            pressed = [window_type for window_type in self.windows if any(button["targetId"] == arguments["targetId"] for button in self.buttons_of(window_type))]
            self.windows.remove(pressed[0])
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
        if tool == "rimworld_rimworld_list_colonists" and getattr(self, "empty_lists_left", 0) > 0:
            self.empty_lists_left -= 1
            return json.loads(json.dumps(RECORDED_LIST_COLONISTS_NONE))
        if tool == "rimworld_rimworld_list_colonists":
            reply = json.loads(json.dumps(RECORDED_LIST_COLONISTS_ONE_ALIVE if self.alive() else RECORDED_LIST_COLONISTS_NONE))
            reply["state"] = self.state()
            return reply
        if tool == "rimworld_colony_pawn_status":
            return RECORDED_PAWN_STATUS if self.alive() else {"pawns": [], "success": True}
        if tool == "rimworld_rimworld_get_map_summary":
            return MAP_SUMMARY
        if tool == "rimworld_rimworld_list_buildings":
            return BUILDINGS_FIRST_PAGE if arguments.get("offset", 0) == 0 else BUILDINGS_LAST_PAGE
        if tool == "rimworld_rimworld_save_game":
            self.saves.append(arguments["saveName"])
            return {"success": True}
        if tool == "rimworld_rimworld_get_cells_info":
            return {
                "state": {
                    "automationReady": True,
                    "visualReady": True,
                    "longEventPending": False,
                    "playable": True,
                    "paused": True,
                }
            }
        raise AssertionError("the driver called an unexpected tool: " + tool)

    def pass_one_chunk(self):
        with open(self.log_path, "a") as log_file:
            for index in range(self.calls_per_chunk):
                log_file.write(mind_log_line(self.tick + index) + "\n")
        with open(run_game.PLAYER_LOG_PATH, "a") as game_log_file:
            for line in self.game_log_lines_per_chunk:
                game_log_file.write(line + "\n")
        if not self.windows:
            self.tick += self.ticks_per_chunk

    def sleep(self, seconds):
        if self.speed != "Paused":
            self.pass_one_chunk()

    def tools_called(self, tool):
        return [arguments for called, arguments in self.calls if called == tool]


def make_plan(**changes):
    values = {
        "run_id": "test",
        "save_name": "starting-save",
        "overseer_on": False,
        "pawn_minds_on": False,
        "days": 2,
        "speed": "Normal",
        "call_cap": None,
        "hands_off": False,
    }
    values.update(changes)
    return run_game.RunPlan(**values)


@pytest.fixture
def run_folders(tmp_path, monkeypatch):
    monkeypatch.setenv("GAME_FORCE_LOAD", "1")
    monkeypatch.setattr(game, "LOAD_PERMISSION_FILE", str(tmp_path / ".allow-load"))
    monkeypatch.setattr(run_game, "STATE_FILE_PATH", str(tmp_path / "state.json"))
    monkeypatch.setattr(run_game, "PLAYER_LOG_PATH", str(tmp_path / "Player.log"))
    log_path = tmp_path / "minds.jsonl"
    log_path.write_text(mind_log_line(1000) + "\n")
    return str(log_path), str(tmp_path / "runs" / "test")


def read_day_lines(run_folder):
    with open(os.path.join(run_folder, "days.jsonl")) as days_file:
        return [json.loads(line) for line in days_file]


def read_run_mind_lines(run_folder):
    with open(os.path.join(run_folder, "minds.jsonl")) as minds_file:
        return [json.loads(line) for line in minds_file]


def test_the_run_folder_keeps_only_this_run_s_mind_lines_each_with_its_day(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path, start_tick=59000, calls_per_chunk=1)
    run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    lines = read_run_mind_lines(run_folder)
    assert [(line["day"], line["tick"]) for line in lines] == [(1, 59000), (2, 84000), (2, 109000)]
    assert all(line["result"] == "Done" for line in lines)


def test_a_vanilla_run_writes_one_line_and_one_save_per_day_and_stops_at_the_day_limit(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path)
    reason = run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    lines = read_day_lines(run_folder)
    assert reason == "the day limit passed: day 2 was the last day"
    assert [line["day"] for line in lines] == [1, 2]
    assert fake.saves == ["run-test-day-1", "run-test-day-2"]
    assert lines[-1]["stoppedBecause"] == reason
    assert lines[0]["modelCalls"] == 0
    assert fake.tools_called("rimworld_rimworld_update_mod_settings")[0]["values"] == {"PawnMindsPlay": False}
    assert fake.tools_called(run_game.CLICK_UI_TARGET_TOOL) == []


GATE_RUN_NULL_REFERENCE_LINES = (
    "2026-12-04 09:31:07.412 ERROR [Verse] System.NullReferenceException: Object reference not set to an instance of an object. [Ref 8BCAB1F1]",
    "    at ColonyAgents.Game.MindReader.Thoughts(Pawn pawn) in ColonyAgents.Game.dll:token 0x6000085+0xb",
    "2026-12-04 09:31:07.530  INFO [Verse] [ColonyAgents] Shad: eat -> Done: eating packaged survival meal",
)


def test_each_day_line_counts_the_game_s_error_lines_and_shows_the_first(run_folders, tmp_path):
    log_path, run_folder = run_folders
    (tmp_path / "Player.log").write_text("2026-12-04 08:57:00.000 ERROR [Verse] an error from before the run\n")
    fake = FakeGame(log_path, game_log_lines_per_chunk=GATE_RUN_NULL_REFERENCE_LINES)
    run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    lines = read_day_lines(run_folder)
    assert [line["gameErrors"] for line in lines] == [3, 2]
    assert lines[0]["firstGameError"].startswith("System.NullReferenceException")


def test_a_day_with_no_game_errors_says_none(run_folders):
    log_path, run_folder = run_folders
    run_game.run_game(FakeGame(log_path).call, make_plan(), log_path, run_folder)
    lines = read_day_lines(run_folder)
    assert [(line["gameErrors"], line["firstGameError"]) for line in lines] == [(0, None), (0, None)]


def test_each_day_line_takes_usable_meals_from_the_state_file(run_folders, tmp_path):
    log_path, run_folder = run_folders
    write_state_file(tmp_path / "state.json", 9)
    run_game.run_game(FakeGame(log_path).call, make_plan(), log_path, run_folder)
    assert [line["usableMeals"] for line in read_day_lines(run_folder)] == [9, 9]


def test_each_day_line_has_no_meal_count_without_a_state_file(run_folders):
    log_path, run_folder = run_folders
    run_game.run_game(FakeGame(log_path).call, make_plan(), log_path, run_folder)
    assert [line["usableMeals"] for line in read_day_lines(run_folder)] == [None, None]


def test_the_driver_loads_the_save_once_and_never_again(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path, death_tick=100000)
    run_game.run_game(fake.call, make_plan(days=5), log_path, run_folder)
    loads = fake.tools_called(game.LOAD_TOOL)
    assert len(loads) == 1
    assert loads[0]["saveName"] == "starting-save"


def test_the_load_waits_until_the_game_is_drawing_frames_and_leaves_it_paused(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path)
    run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    load = fake.tools_called(game.LOAD_TOOL)[0]
    assert load["readiness"] == "visual"
    assert load["pauseIfNeeded"] is True


def test_the_driver_waits_for_the_colonist_to_appear_after_a_load(run_folders, monkeypatch):
    log_path, run_folder = run_folders
    monkeypatch.setattr(run_game.time, "sleep", lambda seconds: None)
    fake = FakeGame(log_path, empty_lists_after_load=4)
    reason = run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert reason == "the day limit passed: day 2 was the last day"
    assert [line["alive"] for line in read_day_lines(run_folder)] == [True, True]


def test_the_driver_does_not_pause_until_the_colonist_has_appeared_after_a_load(run_folders, monkeypatch):
    log_path, run_folder = run_folders
    monkeypatch.setattr(run_game.time, "sleep", lambda seconds: None)
    fake = FakeGame(log_path, empty_lists_after_load=4)
    run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    tools_in_order = [tool for tool, arguments in fake.calls]
    after_load = tools_in_order[tools_in_order.index(game.LOAD_TOOL) + 1:]
    first_pause = after_load.index("rimworld_rimworld_pause_game")
    assert after_load[:first_pause] == ["rimworld_rimworld_list_colonists"] * 5


def test_the_driver_gives_up_when_no_colonist_appears_after_a_load(run_folders, monkeypatch):
    log_path, run_folder = run_folders
    monkeypatch.setattr(run_game.time, "sleep", lambda seconds: None)
    fake = FakeGame(log_path, empty_lists_after_load=10**6)
    with pytest.raises(SystemExit, match="no colonist appeared"):
        run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert fake.tools_called(game.PLAY_FOR_TOOL) == []


def test_the_run_stops_and_saves_when_the_colonist_dies(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path, death_tick=100000)
    reason = run_game.run_game(fake.call, make_plan(days=5), log_path, run_folder)
    lines = read_day_lines(run_folder)
    assert reason == "every colonist died"
    assert [(line["day"], line["alive"]) for line in lines] == [(1, True), (2, False)]
    assert fake.saves == ["run-test-day-1", "run-test-day-2"]


def read_verdict(run_folder):
    with open(os.path.join(run_folder, "verdict.json")) as verdict_file:
        return json.load(verdict_file)


def test_a_full_run_with_enough_meals_ends_with_a_pass(run_folders, tmp_path, capsys):
    log_path, run_folder = run_folders
    write_state_file(tmp_path / "state.json", 9)
    run_game.run_game(FakeGame(log_path).call, make_plan(), log_path, run_folder)
    assert read_verdict(run_folder) == {"passed": True, "failures": []}
    assert "PASS" in capsys.readouterr().out


def test_a_run_where_the_colonist_dies_ends_with_a_fail_naming_them(run_folders, tmp_path, capsys):
    log_path, run_folder = run_folders
    write_state_file(tmp_path / "state.json", 9)
    run_game.run_game(FakeGame(log_path, death_tick=100000).call, make_plan(days=5), log_path, run_folder)
    verdict = read_verdict(run_folder)
    assert verdict["passed"] is False
    assert any("Snorton" in failure for failure in verdict["failures"])
    assert "FAIL" in capsys.readouterr().out


def test_a_pawn_minds_run_stops_when_the_call_cap_trips_and_counts_only_new_log_lines(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path, ticks_per_chunk=1500, calls_per_chunk=2)
    reason = run_game.run_game(fake.call, make_plan(pawn_minds_on=True, call_cap=5, days=5), log_path, run_folder)
    lines = read_day_lines(run_folder)
    assert reason == "the call cap of 5 model calls on day 1 was reached (5 for each of 1 colonists)"
    assert lines[-1]["modelCalls"] == 6
    assert fake.tools_called("rimworld_rimworld_update_mod_settings")[0]["values"] == {
        "PawnMindsPlay": True,
        "MostCallsPerDay": 5,
    }


def game_after_command_line(run_folders, monkeypatch, words):
    log_path, run_folder = run_folders
    monkeypatch.setattr(sys, "argv", ["run_game.py", "--id", "test", *words])
    monkeypatch.setattr(run_game, "MIND_LOG_PATH", log_path)
    monkeypatch.setattr(run_game, "RUNS_FOLDER", os.path.dirname(run_folder))
    fake = FakeGame(log_path)
    monkeypatch.setattr(game, "call_game_tool_json", fake.call)
    run_game.main()
    return fake


def test_the_command_line_presses_play_on_the_overseer_strip(run_folders, monkeypatch):
    fake = game_after_command_line(run_folders, monkeypatch, ["--overseer", "on"])
    assert fake.tools_called(run_game.UPDATE_MOD_SETTINGS_TOOL)[0]["values"] == {"PawnMindsPlay": False}
    assert fake.tools_called(run_game.CLICK_UI_TARGET_TOOL) == [{"targetId": "strip-button"}]
    assert fake.overseer_plays is True


def test_a_run_without_the_overseer_takes_control_of_a_save_it_was_playing(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path)
    fake.overseer_plays = True
    run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert fake.overseer_plays is False


def test_a_run_stops_before_it_starts_when_the_overseer_strip_is_missing(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path)
    fake.no_strip = True
    with pytest.raises(SystemExit) as stopped:
        run_game.run_game(fake.call, make_plan(overseer_on=True), log_path, run_folder)
    assert "OverseerStrip" in str(stopped.value)


def test_a_stalled_run_stops_with_the_game_flags_in_the_reason(run_folders):
    log_path, run_folder = run_folders
    fake = FakeGame(log_path, ticks_per_chunk=0)
    reason = run_game.run_game(fake.call, make_plan(days=5), log_path, run_folder)
    assert reason.startswith("time stopped passing")
    assert "longEventPending=False" in reason
    assert "visualReady=True" in reason
    assert read_day_lines(run_folder)[-1]["stoppedBecause"] == reason


def test_the_driver_refuses_to_write_over_an_earlier_run(run_folders):
    log_path, run_folder = run_folders
    os.makedirs(run_folder)
    with open(os.path.join(run_folder, "days.jsonl"), "w") as days_file:
        days_file.write("{}\n")
    fake = FakeGame(log_path)
    with pytest.raises(SystemExit):
        run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert fake.calls == []


def test_a_refused_load_stops_before_anything_else_runs(run_folders, monkeypatch):
    log_path, run_folder = run_folders
    monkeypatch.delenv("GAME_FORCE_LOAD")
    fake = FakeGame(log_path)
    with pytest.raises(SystemExit) as stopped:
        run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert "Snorton is alive" in str(stopped.value)
    assert fake.tools_called(game.LOAD_TOOL) == []


def test_the_load_permission_file_lets_the_runner_load_once_and_is_used_up(run_folders, monkeypatch, tmp_path):
    log_path, run_folder = run_folders
    monkeypatch.delenv("GAME_FORCE_LOAD")
    permission_file = tmp_path / ".allow-load"
    permission_file.write_text("")
    fake = FakeGame(log_path)
    run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert len(fake.tools_called(game.LOAD_TOOL)) == 1
    assert not permission_file.exists()


def hands_off_game(log_path, monkeypatch, **fake_settings):
    fake = FakeGame(log_path, **fake_settings)
    monkeypatch.setattr(run_game.time, "sleep", fake.sleep)
    return fake


def test_a_hands_off_run_sets_the_speed_once_and_never_plays_closes_or_clicks(run_folders, monkeypatch, tmp_path):
    log_path, run_folder = run_folders
    write_state_file(tmp_path / "state.json", 9)
    fake = hands_off_game(log_path, monkeypatch)
    reason = run_game.run_game(fake.call, make_plan(hands_off=True, speed="Fast"), log_path, run_folder)
    assert reason == "the day limit passed: day 2 was the last day"
    assert fake.tools_called(run_game.SET_TIME_SPEED_TOOL) == [{"speed": "Fast"}]
    assert fake.tools_called(game.PLAY_FOR_TOOL) == []
    assert fake.tools_called(run_game.CLOSE_WINDOW_TOOL) == []
    assert fake.tools_called(run_game.CLICK_UI_TARGET_TOOL) == []
    assert read_verdict(run_folder) == {"passed": True, "failures": [], "interventions": []}


def test_after_setup_a_hands_off_run_sends_only_reads_and_daily_saves(run_folders, monkeypatch):
    log_path, run_folder = run_folders
    fake = hands_off_game(log_path, monkeypatch)
    run_game.run_game(fake.call, make_plan(hands_off=True), log_path, run_folder)
    tools_in_order = [tool for tool, arguments in fake.calls]
    after_setup = tools_in_order[tools_in_order.index(run_game.SET_TIME_SPEED_TOOL) + 1:]
    assert set(after_setup) <= run_game.READ_TOOLS | {run_game.SAVE_TOOL}


def test_each_hands_off_day_line_records_its_save_as_outside_input(run_folders, monkeypatch):
    log_path, run_folder = run_folders
    fake = hands_off_game(log_path, monkeypatch)
    run_game.run_game(fake.call, make_plan(hands_off=True), log_path, run_folder)
    saves_in_day_lines = [
        [entry["arguments"]["saveName"] for entry in line["outsideInput"] if entry["tool"] == run_game.SAVE_TOOL]
        for line in read_day_lines(run_folder)
    ]
    assert saves_in_day_lines == [["run-test-day-1"], ["run-test-day-2"]]
    assert fake.saves == ["run-test-day-1", "run-test-day-2"]


def test_a_hands_off_run_stops_at_a_naming_dialog_and_names_it_without_clicking(run_folders, monkeypatch):
    log_path, run_folder = run_folders
    fake = hands_off_game(log_path, monkeypatch, pausing_windows=(run_game.NAMING_DIALOG_TYPE,))
    reason = run_game.run_game(fake.call, make_plan(hands_off=True, days=5), log_path, run_folder)
    assert reason.startswith("time stopped passing")
    assert run_game.NAMING_DIALOG_TYPE in reason
    assert fake.windows == [run_game.NAMING_DIALOG_TYPE]
    assert fake.tools_called(run_game.CLICK_UI_TARGET_TOOL) == []
    assert fake.tools_called(run_game.CLOSE_WINDOW_TOOL) == []
    verdict = read_verdict(run_folder)
    assert verdict["passed"] is False
    assert verdict["interventions"] == []


def test_a_stray_input_in_a_hands_off_run_is_refused_recorded_and_fails_the_verdict(run_folders, monkeypatch, tmp_path):
    log_path, run_folder = run_folders
    write_state_file(tmp_path / "state.json", 9)
    fake = hands_off_game(log_path, monkeypatch)
    let_time_pass = run_game.let_time_pass
    press = {"key": "H", "ctrl": True, "shift": True}

    def press_the_action_hotkey_then_let_time_pass(call_tool, plan):
        call_tool("rimworld_rimworld_press_key", press)
        let_time_pass(call_tool, plan)

    monkeypatch.setattr(run_game, "let_time_pass", press_the_action_hotkey_then_let_time_pass)
    run_game.run_game(fake.call, make_plan(hands_off=True), log_path, run_folder)
    verdict = read_verdict(run_folder)
    assert fake.tools_called("rimworld_rimworld_press_key") == []
    assert verdict["passed"] is False
    assert verdict["interventions"][0] == {"tool": "rimworld_rimworld_press_key", "arguments": press, "day": 1}
    assert {intervention["day"] for intervention in verdict["interventions"]} == {1, 2}
    assert len(verdict["failures"]) == len(verdict["interventions"])


def test_a_run_without_hands_off_never_sets_the_speed_and_keeps_its_verdict_shape(run_folders, tmp_path):
    log_path, run_folder = run_folders
    write_state_file(tmp_path / "state.json", 9)
    fake = FakeGame(log_path)
    run_game.run_game(fake.call, make_plan(), log_path, run_folder)
    assert fake.tools_called(run_game.SET_TIME_SPEED_TOOL) == []
    assert all("outsideInput" not in line for line in read_day_lines(run_folder))
    assert read_verdict(run_folder) == {"passed": True, "failures": []}


def test_the_command_line_turns_on_hands_off(run_folders, monkeypatch):
    log_path, run_folder = run_folders
    monkeypatch.setattr(sys, "argv", ["run_game.py", "--id", "test", "--hands-off"])
    monkeypatch.setattr(run_game, "MIND_LOG_PATH", log_path)
    monkeypatch.setattr(run_game, "RUNS_FOLDER", os.path.dirname(run_folder))
    fake = hands_off_game(log_path, monkeypatch)
    monkeypatch.setattr(game, "call_game_tool_json", fake.call)
    run_game.main()
    assert fake.tools_called(game.PLAY_FOR_TOOL) == []
    assert len(fake.tools_called(run_game.SET_TIME_SPEED_TOOL)) == 1
