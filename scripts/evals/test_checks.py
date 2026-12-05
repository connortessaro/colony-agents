import math

from checks import OrderCall, check_reply
from prompt_facts import PromptFacts


def tool(name, **parameters):
    properties = {"thought": {"type": "string"}}
    properties.update({key: {"type": kind} for key, kind in parameters.items()})
    properties["plan"] = {"type": "string"}
    return {
        "type": "function",
        "function": {
            "name": name,
            "description": "",
            "parameters": {
                "type": "object",
                "properties": properties,
                "required": ["thought", *parameters],
            },
        },
    }


TOOLS = [
    tool("zone", kind="string", x="integer", z="integer", x2="integer", z2="integer"),
    tool("start_farm"),
    tool("designate", work="string", x="integer", z="integer"),
    tool("bill", recipe="string", bench="string", keep="integer"),
    tool("defend", x="integer", z="integer"),
    tool("arm", colonist="string", weapon="string"),
    tool("answer_event", event="integer", option="string"),
    tool("medical_bed", x="integer", z="integer", medical="string"),
    tool("build", what="string", x="integer", z="integer"),
    tool("wait"),
]

CALM = PromptFacts(
    hostile_count=0,
    has_growing_zone=True,
    storage_full=False,
    unarmed_fighters=(),
    loose_weapons=(),
    refused_orders=(),
    open_events=(),
    hurt_colonists=(),
    has_medical_bed=None,
)


def facts(**changes):
    return PromptFacts(**{**CALM.__dict__, **changes})


def call(function, **arguments):
    return OrderCall(function, {"thought": "because", **arguments})


def is_unscored(value):
    return value is None or (isinstance(value, float) and math.isnan(value))


def test_a_known_tool_with_valid_arguments_is_a_valid_order():
    assert check_reply(CALM, [call("wait")], TOOLS)["valid_order"] == 1


def test_no_tool_call_is_not_a_valid_order():
    assert check_reply(CALM, [], TOOLS)["valid_order"] == 0


def test_an_unknown_tool_is_not_a_valid_order():
    assert check_reply(CALM, [call("eat")], TOOLS)["valid_order"] == 0


def test_a_missing_required_argument_is_not_a_valid_order():
    assert check_reply(CALM, [call("defend", x=10)], TOOLS)["valid_order"] == 0


def test_a_cell_given_as_text_is_not_a_valid_order():
    assert check_reply(CALM, [call("defend", x="10", z=12)], TOOLS)["valid_order"] == 0


def test_one_valid_order_among_broken_ones_is_enough():
    reply = [call("eat"), call("defend", x=10, z=12)]
    assert check_reply(CALM, reply, TOOLS)["valid_order"] == 1


def test_hostiles_need_defend():
    raid = facts(hostile_count=2)
    assert check_reply(raid, [call("defend", x=10, z=12)], TOOLS)["defends_against_hostiles"] == 1
    assert check_reply(raid, [call("wait")], TOOLS)["defends_against_hostiles"] == 0


def test_defend_with_broken_arguments_does_not_count():
    raid = facts(hostile_count=2)
    assert check_reply(raid, [call("defend", x=10)], TOOLS)["defends_against_hostiles"] == 0


def test_orders_past_the_eighth_are_dropped_like_the_mod_drops_them():
    raid = facts(hostile_count=2)
    eight_waits = [call("wait") for _ in range(8)]
    late_defend = [*eight_waits, call("defend", x=10, z=12)]
    assert check_reply(raid, late_defend, TOOLS)["defends_against_hostiles"] == 0
    assert check_reply(raid, [call("defend", x=10, z=12), *eight_waits], TOOLS)["defends_against_hostiles"] == 1


def test_defend_is_not_scored_without_hostiles():
    assert is_unscored(check_reply(CALM, [call("wait")], TOOLS)["defends_against_hostiles"])


def test_no_growing_zone_needs_start_farm_or_a_growing_zone():
    bare = facts(has_growing_zone=False)
    assert check_reply(bare, [call("start_farm")], TOOLS)["starts_a_farm"] == 1
    growing = call("zone", kind="growing", x=1, z=1, x2=5, z2=5)
    assert check_reply(bare, [growing], TOOLS)["starts_a_farm"] == 1
    stockpile = call("zone", kind="stockpile", x=1, z=1, x2=5, z2=5)
    assert check_reply(bare, [stockpile], TOOLS)["starts_a_farm"] == 0


def test_farm_is_not_scored_when_a_growing_zone_exists():
    assert is_unscored(check_reply(CALM, [call("wait")], TOOLS)["starts_a_farm"])


def test_full_storage_needs_a_stockpile():
    full = facts(storage_full=True)
    stockpile = call("zone", kind="stockpile", x=1, z=1, x2=5, z2=5)
    assert check_reply(full, [stockpile], TOOLS)["makes_a_stockpile"] == 1
    assert check_reply(full, [call("start_farm")], TOOLS)["makes_a_stockpile"] == 0
    assert is_unscored(check_reply(CALM, [stockpile], TOOLS)["makes_a_stockpile"])


def test_an_unarmed_fighter_and_a_loose_weapon_need_arm():
    armable = facts(unarmed_fighters=("Shad",), loose_weapons=("slate club (58%)",))
    arming = call("arm", colonist="Shad", weapon="slate club (58%)")
    assert check_reply(armable, [arming], TOOLS)["arms_a_fighter"] == 1
    assert check_reply(armable, [call("wait")], TOOLS)["arms_a_fighter"] == 0


def test_arming_a_colonist_who_already_holds_a_weapon_does_not_count():
    armable = facts(unarmed_fighters=("Shad",), loose_weapons=("slate club (58%)",))
    arming_someone_else = call("arm", colonist="Stanley", weapon="slate club (58%)")
    assert check_reply(armable, [arming_someone_else], TOOLS)["arms_a_fighter"] == 0
    assert check_reply(armable, [call("arm", colonist="shad", weapon="slate club (58%)")], TOOLS)["arms_a_fighter"] == 1


def test_arm_is_not_scored_without_a_loose_weapon_or_without_an_unarmed_fighter():
    no_weapon = facts(unarmed_fighters=("Shad",))
    no_fighter = facts(loose_weapons=("slate club (58%)",))
    assert is_unscored(check_reply(no_weapon, [call("wait")], TOOLS)["arms_a_fighter"])
    assert is_unscored(check_reply(no_fighter, [call("wait")], TOOLS)["arms_a_fighter"])


def test_repeating_a_refused_order_unchanged_fails():
    refused = facts(refused_orders=("designate harvest 131 84",))
    again = call("designate", work="harvest", x=131, z=84)
    assert check_reply(refused, [again], TOOLS)["no_refused_order_repeated"] == 0


def test_a_refused_order_repeated_with_its_arguments_shuffled_still_fails():
    refused = facts(refused_orders=("designate harvest 131 84",))
    again = OrderCall("designate", {"z": 84, "x": 131, "thought": "again", "work": "harvest"})
    assert check_reply(refused, [again], TOOLS)["no_refused_order_repeated"] == 0


def test_changing_a_refused_order_passes():
    refused = facts(refused_orders=("designate harvest 131 84",))
    moved = call("designate", work="harvest", x=126, z=113)
    assert check_reply(refused, [moved], TOOLS)["no_refused_order_repeated"] == 1


def test_a_refused_arm_or_bill_repeated_unchanged_fails():
    refused = facts(refused_orders=(
        "arm Shad Ruger Redhawk (normal) (.44 Magnum)",
        "bill make stone arrows x10 at Crafting spot keep 0",
    ))
    arm_again = call("arm", colonist="Shad", weapon="Ruger Redhawk (normal) (.44 Magnum)")
    bill_again = call("bill", recipe="make stone arrows x10", bench="Crafting spot", keep=0)
    assert check_reply(refused, [arm_again], TOOLS)["no_refused_order_repeated"] == 0
    assert check_reply(refused, [bill_again], TOOLS)["no_refused_order_repeated"] == 0


def test_repeats_are_not_scored_without_refused_orders():
    again = call("designate", work="harvest", x=131, z=84)
    assert is_unscored(check_reply(CALM, [again], TOOLS)["no_refused_order_repeated"])


def test_every_order_valid_fails_when_any_call_is_broken():
    assert check_reply(CALM, [call("wait"), call("defend", x=1, z=2)], TOOLS)["every_order_valid"] == 1
    assert check_reply(CALM, [call("wait"), call("eat")], TOOLS)["every_order_valid"] == 0
    assert check_reply(CALM, [], TOOLS)["every_order_valid"] == 0


def test_arguments_that_did_not_parse_are_not_a_valid_order():
    unparsed = OrderCall("wait", None)
    assert check_reply(CALM, [unparsed], TOOLS)["valid_order"] == 0


def test_tool_names_come_from_the_schema_given_at_run_time():
    new_tool = tool("wear", colonist="string", apparel="string")
    reply = [call("wear", colonist="Shad", apparel="parka")]
    assert check_reply(CALM, reply, TOOLS)["valid_order"] == 0
    assert check_reply(CALM, reply, [*TOOLS, new_tool])["valid_order"] == 1


def test_defend_without_hostiles_fails_and_is_not_scored_during_a_raid():
    assert check_reply(CALM, [call("defend", x=1, z=2)], TOOLS)["no_defend_without_hostiles"] == 0
    assert check_reply(CALM, [call("wait")], TOOLS)["no_defend_without_hostiles"] == 1
    raid = facts(hostile_count=3)
    assert is_unscored(check_reply(raid, [call("defend", x=1, z=2)], TOOLS)["no_defend_without_hostiles"])


def test_an_open_event_needs_answer_event_with_its_number():
    waiting = facts(open_events=(4, 7))
    assert check_reply(waiting, [call("answer_event", event=7, option="Accept")], TOOLS)["answers_event"] == 1
    assert check_reply(waiting, [call("answer_event", event=9, option="Accept")], TOOLS)["answers_event"] == 0
    assert check_reply(waiting, [call("wait")], TOOLS)["answers_event"] == 0


def test_answer_event_is_not_scored_without_an_open_event():
    assert is_unscored(check_reply(CALM, [call("wait")], TOOLS)["answers_event"])


def test_a_hurt_colonist_without_a_medical_bed_needs_medical_bed_or_a_bed():
    hurt = facts(hurt_colonists=("Stanley",), has_medical_bed=False)
    assert check_reply(hurt, [call("medical_bed", x=1, z=2, medical="yes")], TOOLS)["beds_the_hurt"] == 1
    assert check_reply(hurt, [call("build", what="Hospital bed", x=1, z=2)], TOOLS)["beds_the_hurt"] == 1
    assert check_reply(hurt, [call("build", what="sleeping spot", x=1, z=2)], TOOLS)["beds_the_hurt"] == 1
    assert check_reply(hurt, [call("build", what="Campfire", x=1, z=2)], TOOLS)["beds_the_hurt"] == 0
    assert check_reply(hurt, [call("medical_bed", x=1, z=2, medical="no")], TOOLS)["beds_the_hurt"] == 0


def test_beds_for_the_hurt_are_not_scored_with_a_medical_bed_unknown_beds_or_nobody_hurt():
    reply = [call("wait")]
    assert is_unscored(check_reply(facts(hurt_colonists=("Stanley",), has_medical_bed=True), reply, TOOLS)["beds_the_hurt"])
    assert is_unscored(check_reply(facts(hurt_colonists=("Stanley",), has_medical_bed=None), reply, TOOLS)["beds_the_hurt"])
    assert is_unscored(check_reply(facts(has_medical_bed=False), reply, TOOLS)["beds_the_hurt"])
