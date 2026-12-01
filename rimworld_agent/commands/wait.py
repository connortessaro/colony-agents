import argparse
import json

from rimworld_agent.client import GameClient
from rimworld_agent.commands.command import Command
from rimworld_agent.commands.state import print_state
from rimworld_agent.waits import (
    CONDITION_EXAMPLES,
    StopCondition,
    format_dialog,
    outcome_json,
    parse_stop_condition,
    read_pausing_dialog,
    stopped_by_dialog,
    wait_game_hours,
    wait_until,
)


def stop_condition_argument(text: str) -> StopCondition:
    try:
        return parse_stop_condition(text)
    except ValueError as error:
        raise argparse.ArgumentTypeError(str(error)) from error


def add_arguments(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("hours", type=float, help="In-game hours to wait")
    parser.add_argument(
        "--until",
        type=stop_condition_argument,
        help=f"Wait in short steps and stop as soon as this holds: {CONDITION_EXAMPLES}. hostile-within:N stops when a hostile is N cells or fewer from a colonist. hurt stops when a colonist loses health. bleeding-under:H stops when a colonist would die from bleeding in under H hours.",
    )


def run(arguments: argparse.Namespace, client: GameClient) -> None:
    if arguments.until is None:
        last_reply = wait_game_hours(client, arguments.hours)
        print(f"Wait ended: {json.dumps(last_reply)}")
    else:
        outcome = wait_until(client, arguments.hours, arguments.until)
        last_reply = outcome.last_reply
        print(f"Wait ended: {json.dumps(outcome_json(outcome))}")
    if stopped_by_dialog(last_reply):
        print(format_dialog(read_pausing_dialog(client)))
    print()
    print_state(client)


WAIT = Command(
    name="wait",
    help="Let game time run, pause again when it ends, then print the state.",
    add_arguments=add_arguments,
    run=run,
)
