import argparse
import json

from rimworld_agent.client import GameClient
from rimworld_agent.commands.command import Command
from rimworld_agent.why import format_why, read_why, why_json


def add_arguments(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("pawn", help="Pawn id, such as Human997")
    parser.add_argument("--json", action="store_true", help="Print the facts as JSON.")


def run(arguments: argparse.Namespace, client: GameClient) -> None:
    why = read_why(client, arguments.pawn)
    if arguments.json:
        print(json.dumps(why_json(why), indent=1))
    else:
        print(format_why(why))


WHY = Command(
    name="why",
    help="Print the facts that decide a pawn's next job: job, drafted, hostility response, hold area, nearest hostile and recent log, with warnings.",
    add_arguments=add_arguments,
    run=run,
)
