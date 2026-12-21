import json
import os
import sys
import urllib.error
import urllib.request

import xml.etree.ElementTree as ElementTree

import pytest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import run_game
import verify
from fake_model import FakeModel, colonist_asking


def post_chat(fake):
    request = urllib.request.Request(fake.base_url + "/chat/completions", data=b"{}", headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=5) as response:
            return response.status, json.load(response)
    except urllib.error.HTTPError as refused:
        return refused.code, json.load(refused)


def test_the_fake_model_answers_keep_going_with_a_thought():
    fake = FakeModel().start()
    try:
        status, reply = post_chat(fake)
    finally:
        fake.stop()
    call = reply["choices"][0]["message"]["tool_calls"][0]["function"]
    assert status == 200
    assert call["name"] == "keep_going"
    assert json.loads(call["arguments"])["thought"]
    assert fake.requests_received == 1


def test_the_fake_model_refuses_the_key_when_told_to():
    fake = FakeModel().start()
    fake.status_to_answer = 401
    try:
        status, reply = post_chat(fake)
    finally:
        fake.stop()
    assert status == 401
    assert "error" in reply


def test_the_fake_model_file_points_the_mod_at_the_fake():
    fake = FakeModel().start()
    try:
        lines = dict(line.split("=", 1) for line in fake.model_file_text().splitlines())
    finally:
        fake.stop()
    assert lines["baseUrl"] == fake.base_url
    assert lines["apiKey"] and lines["model"]


def test_a_game_started_before_the_dll_was_built_is_stale():
    assert verify.game_is_stale(game_started_at=100.0, dll_modified_at=200.0)
    assert not verify.game_is_stale(game_started_at=300.0, dll_modified_at=200.0)
    assert verify.game_is_stale(game_started_at=None, dll_modified_at=200.0)


def test_only_errors_from_the_mod_count_as_mod_errors():
    entries = [
        {"Level": "error", "Message": "Resolution too small (960x540)", "StackTrace": "at RimWorld.ResolutionUtility.Update()"},
        {"Level": "error", "Message": "Exception ticking", "StackTrace": "at ColonyAgents.Game.MindsComponent.GameComponentTick()"},
        {"Level": "info", "Message": "[ColonyAgents] AI minds stopped in this game: HTTP 401", "StackTrace": ""},
    ]
    assert verify.mod_errors(entries) == ["Exception ticking"]


def test_a_check_with_a_failed_step_fails():
    record = verify.CheckRecord()
    record.expect("first", True, "")
    record.expect("second", False, "the reason")
    assert not record.passed
    assert not verify.CheckRecord().passed


PREFS = "<PrefsData>\n  <volumeMaster>0.5297143</volumeMaster>\n  <volumeMusic>0.4</volumeMusic>\n  <automaticPauseMode>MajorThreat</automaticPauseMode>\n  <devMode>False</devMode>\n</PrefsData>"


def test_checks_turn_on_dev_mode_mute_the_game_and_stop_the_automatic_pause_in_the_prefs():
    for_checks = verify.prefs_for_checks(PREFS)
    assert "<devMode>True</devMode>" in for_checks
    assert "<volumeMaster>0</volumeMaster>" in for_checks
    assert "<volumeMusic>0.4</volumeMusic>" in for_checks
    assert run_game.AUTOMATIC_PAUSE_OFF in for_checks
    assert verify.prefs_for_checks(for_checks) == for_checks


def test_a_check_names_the_mods_missing_from_the_game_folder():
    assert verify.mods_missing_from(["ColonyAgents", "RimBridgeServer", "CombatExtended"]) == []
    assert verify.mods_missing_from(["CombatExtended"]) == ["ColonyAgents", "RimBridgeServer"]


def test_a_check_reads_which_pawns_have_a_mind_in_a_save():
    save = ElementTree.fromstring(
        "<savegame><game><components>"
        "<li Class=\"ColonyAgents.Game.ActionFileHotkey\" />"
        "<li Class=\"ColonyAgents.Game.MindsComponent\"><minds>"
        "<li><pawnId>542</pawnId><planNote>eat</planNote></li><li><pawnId>601</pawnId></li>"
        "</minds></li>"
        "</components></game></savegame>"
    )
    assert verify.mind_pawn_ids_in_save(save) == {542, 601}


def test_a_save_without_the_minds_component_stops_the_check():
    with pytest.raises(SystemExit, match="MindsComponent"):
        verify.mind_pawn_ids_in_save(ElementTree.fromstring("<savegame><game /></savegame>"))


MIND_TAB_LAYOUT = {
    "surfaces": [
        {"type": "RimWorld.MainTabWindow_Inspect", "elements": [{"kind": "button", "label": "Mind"}, {"kind": "label", "label": "Lu, Hunter"}]},
        {
            "type": "Verse.ImmediateWindow",
            "elements": [
                {"kind": "label", "label": "Last thought"},
                {"kind": "label", "label": "Food first."},
                {"kind": "label", "label": "Decisions, newest first"},
                {"kind": "scroll_view", "label": None},
                {"kind": "label", "label": "Day 1, 7h   say"},
                {"kind": "label", "label": "Done: you said it"},
                {"kind": "label", "label": "\u201cFood first.\u201d"},
                {"kind": "label", "label": "Day 1, 6h   equip club"},
                {"kind": "label", "label": "Done: you go to equip the club. Outcome: finished"},
            ],
        },
    ]
}
LOGGED_EQUIP = {"action": "equip club", "result": "Done: you go to equip the club", "thought": ""}
LOGGED_SAY = {"action": "say", "result": "Done: you said it", "thought": "Food first."}


def test_a_check_reads_the_rows_of_the_mind_tab():
    rows = verify.mind_tab_rows(verify.mind_tab_labels(MIND_TAB_LAYOUT))
    assert rows == [
        ["Day 1, 7h   say", "Done: you said it", "\u201cFood first.\u201d"],
        ["Day 1, 6h   equip club", "Done: you go to equip the club. Outcome: finished"],
    ]


def test_every_logged_decision_shown_in_order_leaves_none_missing():
    rows = verify.mind_tab_rows(verify.mind_tab_labels(MIND_TAB_LAYOUT))
    assert verify.decisions_missing_from_mind_tab([LOGGED_EQUIP, LOGGED_SAY], rows) == []


def test_a_decision_the_tab_lacks_or_shows_differently_is_missing():
    rows = verify.mind_tab_rows(verify.mind_tab_labels(MIND_TAB_LAYOUT))
    later = {"action": "keep going", "result": "Done: you keep doing what you were doing", "thought": ""}
    other_thought = dict(LOGGED_SAY, thought="Water first.")
    assert verify.decisions_missing_from_mind_tab([LOGGED_EQUIP, LOGGED_SAY, later], rows) == [later]
    assert verify.decisions_missing_from_mind_tab([LOGGED_EQUIP, other_thought], rows) == [other_thought]


def test_prefs_without_a_master_volume_stop_the_check():
    with pytest.raises(SystemExit, match="volumeMaster"):
        verify.prefs_for_checks("<PrefsData>\n  <devMode>True</devMode>\n</PrefsData>")


def test_prefs_without_an_automatic_pause_mode_stop_the_check():
    with pytest.raises(SystemExit, match="automaticPauseMode"):
        verify.prefs_for_checks(PREFS.replace("  <automaticPauseMode>MajorThreat</automaticPauseMode>\n", ""))


def colonist_request(colonist):
    return json.dumps({"messages": [{"role": "user", "content": f"You are {colonist}, age 30, standing at cell (1,2)."}]})


def test_the_fake_model_answers_one_colonist_with_the_tool_a_check_chose_and_keeps_their_prompts():
    fake = FakeModel()
    fake.answer_colonist_with("Nash", "equip", {"label": "club", "thought": "I want the club."})

    _, nash_reply = fake.answer(colonist_request("Nash"))
    _, sam_reply = fake.answer(colonist_request("Sam"))

    called = lambda reply: reply["choices"][0]["message"]["tool_calls"][0]["function"]
    assert called(nash_reply)["name"] == "equip"
    assert json.loads(called(nash_reply)["arguments"])["label"] == "club"
    assert called(sam_reply)["name"] == "keep_going"
    assert fake.prompts_from("Nash") == ["You are Nash, age 30, standing at cell (1,2)."]
    assert fake.prompts_from("Nash", since_request=1) == []


def test_the_fake_model_answers_with_the_chosen_tool_only_once_the_prompt_shows_the_awaited_text():
    fake = FakeModel()
    fake.answer_colonist_with("Erin", "flee", {"thought": "I run."}, only_when_prompt_shows="You are now: melee attacking")
    working = json.dumps({"messages": [{"role": "user", "content": "You are Erin, age 30, standing at cell (1,2).\nYou are now: hauling"}]})
    fighting = json.dumps({"messages": [{"role": "user", "content": "You are Erin, age 30, standing at cell (1,2).\nYou are now: melee attacking Williams"}]})

    called = lambda reply: reply[1]["choices"][0]["message"]["tool_calls"][0]["function"]["name"]
    assert called(fake.answer(working)) == "keep_going"
    assert called(fake.answer(fighting)) == "flee"


def test_the_fake_model_knows_which_colonist_asks():
    request = json.dumps({"messages": [{"role": "system", "content": "I am one colonist"}, {"role": "user", "content": "You are Bojank, age 31, standing at cell (1,2)."}]})
    assert colonist_asking(request) == "Bojank"
    assert colonist_asking("not json") is None


PROMPT_WITH_WORK = """You are Ann, age 31, standing at cell (1,1).
My work priorities, 1 first (RimWorld picks my jobs from these, in this order):
  1: Doctor, Growing
  3: Hauling
  not doing: Research
  cannot do: Art
My schedule: sleep 22-5, anything 6-21; hour 14 is anything.
Time: 5th of Aprimay"""


def test_a_check_reads_the_work_priorities_a_prompt_shows():
    assert verify.work_priorities_in_prompt(PROMPT_WITH_WORK) == {"Doctor": 1, "Growing": 1, "Hauling": 3, "Research": 0, "Art": "cannot"}
    assert verify.prompt_line(PROMPT_WITH_WORK, "My schedule:").startswith("My schedule: sleep 22-5")


def test_a_check_reads_the_work_priorities_the_game_holds():
    status = {"pawns": [{"workPriorities": {"Doctor": 1, "Hauling": 3}, "incapableWork": ["Art"]}]}
    assert verify.work_priorities_in_status(status) == {"Doctor": 1, "Hauling": 3, "Art": "cannot"}


PROMPT_WITH_COLONY = """In sight:
  none
The colony, nearest to me first:
  Stock: Gold x500, Wood x250
  Zones: none
  Buildings:
    Fueled stove at (133,114), 4 cells away
  Blueprints and frames:
    Wall blueprint x3, nearest at (130,110), 6 cells away
    Wall frame at (131,110), 6 cells away
  Bills: none
Time: 5th of Aprimay"""


def test_a_check_reads_the_colony_section_and_counts_one_kind_in_it():
    section = verify.colony_section(PROMPT_WITH_COLONY)
    assert section[0] == verify.COLONY_VIEW_HEADING
    assert section[-1] == "  Bills: none"
    assert verify.count_of_kind(section, "Wall blueprint") == 3
    assert verify.count_of_kind(section, "Wall frame") == 1
    assert verify.count_of_kind(section, "Door blueprint") == 0
    assert verify.colony_section("In sight:\n  none\nTime: 5th of Aprimay") == []


def test_a_check_reads_the_blueprints_and_frames_in_cells_by_the_building_they_become():
    cells_info = {
        "page": {"offset": 0, "returned": 3, "total": 3},
        "cells": [
            {"x": 120, "z": 120, "things": [{"defName": "Blueprint_Door", "label": "Wooden door (blueprint)"}]},
            {"x": 121, "z": 120, "things": [{"defName": "WoodLog", "label": "wood x20"}, {"defName": "Frame_Wall", "label": "Wooden wall (building)"}]},
            {"x": 122, "z": 120, "thingCount": 0},
        ],
    }
    assert verify.planned_builds(cells_info) == {(120, 120): "Door", (121, 120): "Wall"}


def test_a_cells_answer_that_came_in_pages_stops_the_check():
    with pytest.raises(SystemExit):
        verify.planned_builds({"page": {"offset": 0, "returned": 2, "total": 30}, "cells": []})


def test_a_check_reads_the_research_projects_a_prompt_lists_as_able_to_start():
    prompt = "\n".join([
        "Research:",
        "  There is no current project, so nobody researches until a colonist starts one with start_research.",
        "  Can start now (cost: buildings it unlocks):",
        "    pemmican 300",
        "    stonecutting 300: stonecutter's table",
        "    and 14 more",
        "Time: 5th of Aprimay, 5500, hour 14",
    ])
    section = verify.prompt_section(prompt, verify.RESEARCH_HEADING)
    assert section[-1] == "    and 14 more"
    assert verify.open_projects(section) == [("pemmican", 300), ("stonecutting", 300)]
    assert verify.prompt_section("Time: 5th of Aprimay", verify.RESEARCH_HEADING) == []


def test_a_check_reads_the_projects_a_prompt_says_one_colonist_placed():
    prompt = "\n".join([
        "My last decisions, oldest first:",
        "  keep_going: Done: you keep doing what you were doing",
        "",
        verify.OTHERS_PROJECTS_HEADING,
        "  Bo, less than an hour ago: build_room 108 124 3 3",
        "  Cal, 2 hours ago: start_research battery",
        "  Bo, 3 hours ago: add_bill cook simple meal at fueled stove keep 10",
        "",
        "Choose one action now by calling a tool.",
    ])
    assert verify.shared_project_lines(prompt, "Bo") == [
        "Bo, less than an hour ago: build_room 108 124 3 3",
        "Bo, 3 hours ago: add_bill cook simple meal at fueled stove keep 10",
    ]
    assert verify.shared_project_lines("Choose one action now by calling a tool.", "Bo") == []


def test_a_check_reads_the_burning_cells_a_colony_fire_line_counts_and_the_change_it_tells():
    grew = "Fire near the colony at (134,139), (134,140) and 13 more burning cells, 27 to 32 cells away; it grew from 9 to 15 burning cells since I last looked"
    held = "Fire near the colony at (35,10), 25 cells away; it held at 1 burning cell since I last looked"
    started = "Fire near the colony at (35,10), (36,10), 25 to 26 cells away"

    assert (verify.burning_cells_in(grew), verify.fire_change_in(grew)) == (15, (9, 15))
    assert (verify.burning_cells_in(held), verify.fire_change_in(held)) == (1, (1, 1))
    assert (verify.burning_cells_in(started), verify.fire_change_in(started)) == (2, None)
