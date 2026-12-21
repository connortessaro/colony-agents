import json

import colonist_eval
from colonist_eval import ToolChoice
from colonist_situations import SITUATIONS, Situation, colonist

ZAI_BASE_URL = "https://api.z.ai/api/paas/v4"


def tool_names(body):
    return {tool["function"]["name"] for tool in body["tools"]}


def user_message(body):
    return next(message["content"] for message in body["messages"] if message["role"] == "user")


def test_each_situation_becomes_the_request_the_mod_sends_with_its_sensible_tools_on_offer():
    bodies = colonist_eval.request_bodies(SITUATIONS, ZAI_BASE_URL, "glm-5.3-flash")
    assert len(bodies) == len(SITUATIONS)
    for situation, body in zip(SITUATIONS, bodies):
        assert body["model"] == "glm-5.3-flash"
        assert situation.perception.strip() in user_message(body)
        assert set(situation.sensible_tools) <= tool_names(body), situation.name
        for word in situation.memory.get("heard", []):
            assert f"Heard from {word['speaker']}: {word['text']}" in user_message(body)


def test_a_remembered_refusal_reaches_the_prompt_with_its_reason():
    refused = next(situation for situation in SITUATIONS if situation.name == "hungry after eating was refused")
    body = colonist_eval.request_bodies([refused], ZAI_BASE_URL, "glm-5.3-flash")[0]
    assert "eat x2: Refused: no food you can reach" in user_message(body)


def test_a_project_another_colonist_placed_reaches_the_prompt_with_who_placed_it():
    shared = next(situation for situation in SITUATIONS if situation.name == "a builder with no beds after another colonist placed a room")
    body = colonist_eval.request_bodies([shared], ZAI_BASE_URL, "glm-5.3-flash")[0]
    assert "Bo, 1 hour ago: build_room 118 124 3 3" in user_message(body)


def reply_with(*tool_calls, content=""):
    return {"choices": [{"message": {"content": content, "tool_calls": [{"function": {"name": name, "arguments": json.dumps(arguments)}} for name, arguments in tool_calls]}}]}


def test_the_first_tool_call_is_the_choice_and_text_alone_is_no_choice():
    assert colonist_eval.tool_choice_in(reply_with(("equip", {"label": "Plasteel knife"}), ("say", {}))) == ToolChoice("equip", {"label": "Plasteel knife"})
    assert colonist_eval.tool_choice_in(reply_with(content="I would eat.")) is None


SITUATION = Situation("armed", colonist("Ann", "wandering", []), {"attack": {"label": "Kofi"}, "take_shelter": {}})


def test_a_choice_is_sensible_only_with_a_listed_tool_and_the_named_arguments():
    assert colonist_eval.is_sensible(SITUATION, ToolChoice("attack", {"label": "kofi, Mercenary gunner"}))
    assert colonist_eval.is_sensible(SITUATION, ToolChoice("take_shelter", {}))
    assert not colonist_eval.is_sensible(SITUATION, ToolChoice("attack", {"label": "Warg"}))
    assert not colonist_eval.is_sensible(SITUATION, ToolChoice("eat", {}))
    assert not colonist_eval.is_sensible(SITUATION, None)


def test_a_tuple_of_texts_lets_an_argument_contain_any_one_of_them():
    cook_spot = Situation("no way to cook", "perception", {"build": {"what": ("campfire", "stove")}})
    assert colonist_eval.is_sensible(cook_spot, ToolChoice("build", {"what": "Campfire"}))
    assert colonist_eval.is_sensible(cook_spot, ToolChoice("build", {"what": "fueled stove"}))
    assert not colonist_eval.is_sensible(cook_spot, ToolChoice("build", {"what": "bed"}))


def test_the_report_counts_sensible_samples_into_a_pass_rate():
    records = [
        colonist_eval.sample_record(SITUATION, reply_with(("attack", {"label": "Kofi"}))),
        colonist_eval.sample_record(SITUATION, reply_with(content="I hide.")),
    ]
    lines = colonist_eval.report_lines("some-model", [SITUATION], records)
    assert lines[0].startswith("FAIL armed: 1/2 sensible; chose attack, no tool")
    assert lines[-1] == "pass rate for some-model: 1/2 = 50%"


def test_only_a_rate_limit_is_worth_waiting_for():
    assert colonist_eval.is_rate_limit(429, '{"error":{"message":"Rate limit reached for requests"}}')
    assert not colonist_eval.is_rate_limit(429, '{"error":{"code":"1113","message":"Insufficient balance or no resource package. Please recharge."}}')
    assert not colonist_eval.is_rate_limit(500, "rate limit")
