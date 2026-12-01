from typing import Any

from rimworld_agent.arguments import check_arguments


def test_draft_with_id_instead_of_ids_is_refused_with_ids_suggestion(schemas: dict[str, Any]):
    problems = check_arguments("draft", {"id": "Human1", "action": "undraft"}, schemas)

    assert [(problem.kind, problem.name, problem.suggestion) for problem in problems] == [
        ("unknown_argument", "id", "ids")
    ]


def test_draft_with_ids_passes(schemas: dict[str, Any]):
    assert check_arguments("draft", {"ids": "Human1", "action": "undraft"}, schemas) == []


def test_missing_required_argument_is_reported(schemas: dict[str, Any]):
    problems = check_arguments("draft", {"ids": "Human1"}, schemas)

    assert [(problem.kind, problem.name) for problem in problems] == [("missing_argument", "action")]


def test_value_outside_enum_is_reported(schemas: dict[str, Any]):
    problems = check_arguments("set_speed", {"action": "pasue"}, schemas)

    assert [(problem.kind, problem.suggestion) for problem in problems] == [("not_in_enum", "pause")]


def test_wrong_type_is_reported(schemas: dict[str, Any]):
    problems = check_arguments("wait_for_event", {"maxSeconds": "60"}, schemas)

    assert [(problem.kind, problem.name) for problem in problems] == [("wrong_type", "maxSeconds")]


def test_boolean_is_not_accepted_as_integer(schemas: dict[str, Any]):
    problems = check_arguments("wait_for_event", {"maxSeconds": True}, schemas)

    assert [problem.kind for problem in problems] == ["wrong_type"]


def test_unknown_tool_suggests_the_closest_name(schemas: dict[str, Any]):
    problems = check_arguments("list_colonist", {}, schemas)

    assert [(problem.kind, problem.suggestion) for problem in problems] == [("unknown_tool", "list_colonists")]
