import argparse
import json

from rimworld_agent.client import GameClient
from rimworld_agent.commands.command import Command
from rimworld_agent.pawn_log import (
    DEFAULT_LINE_COUNT,
    format_pawn_log,
    pawn_log_json,
    read_pawn_log,
)


def add_arguments(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("pawn", help="Pawn id, such as Human997")
    parser.add_argument("--last", type=int, default=DEFAULT_LINE_COUNT, help=f"How many lines, default {DEFAULT_LINE_COUNT}")
    parser.add_argument("--json", action="store_true", help="Print the lines as JSON.")


def run(arguments: argparse.Namespace, client: GameClient) -> None:
    log = read_pawn_log(client, arguments.pawn, arguments.last)
    if arguments.json:
        print(json.dumps(pawn_log_json(log), indent=1))
    else:
        print(format_pawn_log(log))


LOG = Command(
    name="log",
    help="Print the combat lines of a pawn's log, newest first. Read them before you say what happened in a fight.",
    add_arguments=add_arguments,
    run=run,
)
