
import pytest

from rimworld_agent.client import GameClient, GameRefused
from rimworld_agent.orders import OrderNotChosen, order_by_text
from tests.conftest import RunRw
from tests.replay import ReplayTransport, load_recording

LIST_ARGS = {"id": "Human300", "targetId": "Human45697"}


@pytest.fixture
def replay() -> ReplayTransport:
    return ReplayTransport(load_recording("southern_paunberium_replies.json"))


def test_text_matching_one_option_runs_that_option_by_its_full_label(
    replay: ReplayTransport, client: GameClient
):
    run_args = {**LIST_ARGS, "command": "Strip Szilard"}
    replay.set_reply("order_pawn", run_args, {"ok": True, "executed": "Strip Szilard"})

    order_by_text(client, "Human300", "Human45697", "STRIP")

    assert replay.calls == [("order_pawn", LIST_ARGS), ("order_pawn", run_args)]


def test_queue_appends_the_order_after_the_current_job(
    replay: ReplayTransport, client: GameClient
):
    run_args = {**LIST_ARGS, "command": "Clean barracks", "queue": True}
    replay.set_reply("order_pawn", run_args, {"ok": True})

    order_by_text(client, "Human300", "Human45697", "clean", queue=True)

    assert replay.calls[-1] == ("order_pawn", run_args)


def test_text_matching_no_option_is_refused_with_the_option_list_and_runs_nothing(
    replay: ReplayTransport, client: GameClient
):
    with pytest.raises(OrderNotChosen) as refusal:
        order_by_text(client, "Human300", "Human45697", "rescue")

    assert "Clean barracks" in str(refusal.value)
    assert "Strip Szilard" in str(refusal.value)
    assert replay.calls == [("order_pawn", LIST_ARGS)]


def test_text_matching_two_options_is_refused_and_runs_nothing(
    replay: ReplayTransport, client: GameClient
):
    with pytest.raises(OrderNotChosen):
        order_by_text(client, "Human300", "Human45697", "s")

    assert replay.calls == [("order_pawn", LIST_ARGS)]


def test_options_sent_as_index_label_pairs_are_matched_too(
    replay: ReplayTransport, client: GameClient
):
    replay.set_reply(
        "order_pawn",
        LIST_ARGS,
        {
            "ok": True,
            "options": [
                [0, "Clean barracks"],
                [1, "Strip Szilard"],
                [2, "Prioritize feeding Szilard, Miner"],
            ],
        },
    )
    run_args = {**LIST_ARGS, "command": "Prioritize feeding Szilard, Miner"}
    replay.set_reply("order_pawn", run_args, {"ok": True})

    order_by_text(client, "Human300", "Human45697", "feed")

    assert replay.calls[-1] == ("order_pawn", run_args)


def test_an_exact_label_wins_over_longer_labels_that_contain_it(
    replay: ReplayTransport, client: GameClient
):
    replay.set_reply(
        "order_pawn",
        LIST_ARGS,
        {"ok": True, "options": [[0, "Rescue Szilard"], [1, "Rescue Szilard and stay"]]},
    )
    run_args = {**LIST_ARGS, "command": "Rescue Szilard"}
    replay.set_reply("order_pawn", run_args, {"ok": True})

    order_by_text(client, "Human300", "Human45697", "rescue szilard")

    assert replay.calls[-1] == ("order_pawn", run_args)


def test_a_disabled_match_is_refused_and_runs_nothing(
    replay: ReplayTransport, client: GameClient
):
    replay.set_reply(
        "order_pawn",
        LIST_ARGS,
        {"ok": True, "options": [{"index": 0, "label": "Rescue Szilard", "disabled": True, "disabledReason": "No path"}]},
    )

    with pytest.raises(OrderNotChosen):
        order_by_text(client, "Human300", "Human45697", "rescue")

    assert replay.calls == [("order_pawn", LIST_ARGS)]


def test_an_order_the_game_refuses_raises_game_refused_with_the_reply(
    replay: ReplayTransport, client: GameClient
):
    run_args = {**LIST_ARGS, "command": "Strip Szilard"}
    unreachable = {"ok": False, "error": "Szilard is not reachable"}
    replay.set_reply("order_pawn", run_args, unreachable)

    with pytest.raises(GameRefused) as refusal:
        order_by_text(client, "Human300", "Human45697", "strip")

    assert refusal.value.reply == unreachable
    assert replay.calls == [("order_pawn", LIST_ARGS), ("order_pawn", run_args)]


def test_rw_order_refused_by_the_game_exits_1(replay: ReplayTransport, run_rw: RunRw):
    run_args = {**LIST_ARGS, "command": "Strip Szilard"}
    replay.set_reply("order_pawn", run_args, {"ok": False, "error": "Szilard is not reachable"})

    result = run_rw(["order", "Human300", "Human45697", "strip"], replay)

    assert result.exit_code == 1
    assert result.out == ""


def test_a_refused_order_listing_raises_game_refused(replay: ReplayTransport, client: GameClient):
    replay.set_reply("order_pawn", LIST_ARGS, {"ok": False, "error": "No pawn with id Human300"})

    with pytest.raises(GameRefused):
        order_by_text(client, "Human300", "Human45697", "strip")
