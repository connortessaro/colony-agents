import json
import os
import sys
import urllib.error
import urllib.request

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import verify
from fake_model import FakeModel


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
