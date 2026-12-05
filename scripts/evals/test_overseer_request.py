import json

from overseer_request import parse_request_body

BODY = {
    "model": "",
    "messages": [
        {"role": "system", "content": "I am the overseer."},
        {"role": "user", "content": ""},
    ],
    "tools": [{"type": "function", "function": {"name": "wait", "description": "", "parameters": {"type": "object", "properties": {}, "required": []}}}],
    "tool_choice": "auto",
    "temperature": 0.6,
    "max_tokens": 2048,
    "stream": False,
    "thinking": {"type": "enabled"},
    "reasoning_effort": "low",
}


def test_reads_the_system_text_tools_and_sampling_settings():
    request = parse_request_body(json.dumps(BODY))
    assert request.system == "I am the overseer."
    assert [each["function"]["name"] for each in request.tools] == ["wait"]
    assert request.temperature == 0.6
    assert request.max_tokens == 2048


def test_provider_fields_the_mod_adds_are_sent_as_extra_body():
    request = parse_request_body(json.dumps(BODY))
    assert request.extra_body == {"thinking": {"type": "enabled"}, "reasoning_effort": "low"}


def test_a_request_without_provider_fields_has_an_empty_extra_body():
    plain = {key: value for key, value in BODY.items() if key not in ("thinking", "reasoning_effort")}
    assert parse_request_body(json.dumps(plain)).extra_body == {}
