from collections.abc import Callable
from dataclasses import dataclass
from typing import Any

from prompt_facts import PromptFacts

RIDER_ARGUMENTS = ("thought", "plan", "about_me")
MOST_ORDERS_PER_TURN = 8
BED_WORDS = ("bed", "sleeping spot")


@dataclass(frozen=True)
class OrderCall:
    function: str
    arguments: dict[str, Any] | None


@dataclass(frozen=True)
class Check:
    name: str
    applies: Callable[[PromptFacts], bool]
    passes: Callable[[PromptFacts, list[OrderCall], list[OrderCall]], bool]
    rare_situation: bool


def calls_to(calls: list[OrderCall], function: str) -> list[OrderCall]:
    return [call for call in calls if call.function == function]


def called(calls: list[OrderCall], function: str) -> bool:
    return len(calls_to(calls, function)) > 0


def text_argument(call: OrderCall, name: str) -> str:
    return str(call.arguments.get(name, "")).strip().lower()


def zone_kinds(calls: list[OrderCall]) -> set[str]:
    return {text_argument(call, "kind") for call in calls_to(calls, "zone")}


def arms_an_unarmed_fighter(facts: PromptFacts, calls: list[OrderCall]) -> bool:
    fighters = {name.lower() for name in facts.unarmed_fighters}
    return any(text_argument(call, "colonist") in fighters for call in calls_to(calls, "arm"))


def answers_an_open_event(facts: PromptFacts, calls: list[OrderCall]) -> bool:
    return any(call.arguments.get("event") in facts.open_events for call in calls_to(calls, "answer_event"))


def gives_the_hurt_a_bed(calls: list[OrderCall]) -> bool:
    marks_medical = any(text_argument(call, "medical") == "yes" for call in calls_to(calls, "medical_bed"))
    builds_a_bed = any(
        any(word in text_argument(call, "what") for word in BED_WORDS) for call in calls_to(calls, "build")
    )
    return marks_medical or builds_a_bed


def action_line(call: OrderCall) -> str:
    if call.function == "bill":
        arguments = call.arguments
        return f"bill {arguments.get('recipe')} at {arguments.get('bench')} keep {arguments.get('keep')}"
    values = [
        str(value)
        for name, value in call.arguments.items()
        if name not in RIDER_ARGUMENTS and value not in ("", None)
    ]
    return " ".join([call.function, *values])


def repeats_a_refused_order(facts: PromptFacts, calls: list[OrderCall]) -> bool:
    refused = {order.lower() for order in facts.refused_orders}
    return any(action_line(call).lower() in refused for call in calls)


CHECKS = (
    Check(
        name="valid_order",
        applies=lambda facts: True,
        passes=lambda facts, valid, carried_out: len(valid) > 0,
        rare_situation=False,
    ),
    Check(
        name="every_order_valid",
        applies=lambda facts: True,
        passes=lambda facts, valid, carried_out: len(carried_out) > 0 and len(valid) == len(carried_out),
        rare_situation=False,
    ),
    Check(
        name="defends_against_hostiles",
        applies=lambda facts: facts.hostile_count > 0,
        passes=lambda facts, valid, carried_out: called(valid, "defend"),
        rare_situation=True,
    ),
    Check(
        name="no_defend_without_hostiles",
        applies=lambda facts: facts.hostile_count == 0,
        passes=lambda facts, valid, carried_out: not called(carried_out, "defend"),
        rare_situation=False,
    ),
    Check(
        name="answers_event",
        applies=lambda facts: len(facts.open_events) > 0,
        passes=lambda facts, valid, carried_out: answers_an_open_event(facts, valid),
        rare_situation=True,
    ),
    Check(
        name="beds_the_hurt",
        applies=lambda facts: len(facts.hurt_colonists) > 0 and facts.has_medical_bed is False,
        passes=lambda facts, valid, carried_out: gives_the_hurt_a_bed(valid),
        rare_situation=True,
    ),
    Check(
        name="starts_a_farm",
        applies=lambda facts: not facts.has_growing_zone,
        passes=lambda facts, valid, carried_out: called(valid, "start_farm") or "growing" in zone_kinds(valid),
        rare_situation=True,
    ),
    Check(
        name="makes_a_stockpile",
        applies=lambda facts: facts.storage_full,
        passes=lambda facts, valid, carried_out: "stockpile" in zone_kinds(valid),
        rare_situation=True,
    ),
    Check(
        name="arms_a_fighter",
        applies=lambda facts: len(facts.unarmed_fighters) > 0 and len(facts.loose_weapons) > 0,
        passes=lambda facts, valid, carried_out: arms_an_unarmed_fighter(facts, valid),
        rare_situation=True,
    ),
    Check(
        name="no_refused_order_repeated",
        applies=lambda facts: len(facts.refused_orders) > 0,
        passes=lambda facts, valid, carried_out: not repeats_a_refused_order(facts, valid),
        rare_situation=False,
    ),
)


def schemas_by_tool(tools: list[dict[str, Any]]) -> dict[str, dict[str, Any]]:
    return {tool["function"]["name"]: tool["function"]["parameters"] for tool in tools}


PYTHON_TYPES_FOR_JSON_TYPE = {
    "string": (str,),
    "integer": (int,),
    "number": (int, float),
    "boolean": (bool,),
}


def has_type(value: Any, json_type: str) -> bool:
    if isinstance(value, bool) and json_type != "boolean":
        return False
    return isinstance(value, PYTHON_TYPES_FOR_JSON_TYPE[json_type])


def is_valid(call: OrderCall, schemas: dict[str, dict[str, Any]]) -> bool:
    schema = schemas.get(call.function)
    if schema is None or not isinstance(call.arguments, dict):
        return False
    if any(name not in call.arguments for name in schema["required"]):
        return False
    return all(
        has_type(value, schema["properties"][name]["type"])
        for name, value in call.arguments.items()
        if name in schema["properties"]
    )


def in_schema_order(call: OrderCall, schema: dict[str, Any]) -> OrderCall:
    order = list(schema["properties"])
    ordered = sorted(call.arguments.items(), key=lambda item: order.index(item[0]) if item[0] in order else len(order))
    return OrderCall(call.function, dict(ordered))


def check_reply(facts: PromptFacts, calls: list[OrderCall], tools: list[dict[str, Any]]) -> dict[str, float | None]:
    schemas = schemas_by_tool(tools)
    carried_out = calls[:MOST_ORDERS_PER_TURN]
    valid_calls = [in_schema_order(call, schemas[call.function]) for call in carried_out if is_valid(call, schemas)]
    results: dict[str, float | None] = {}
    for check in CHECKS:
        if not check.applies(facts):
            results[check.name] = None
        elif check.passes(facts, valid_calls, carried_out):
            results[check.name] = 1.0
        else:
            results[check.name] = 0.0
    return results
