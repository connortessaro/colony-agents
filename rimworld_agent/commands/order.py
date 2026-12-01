import argparse
import json

from rimworld_agent.client import GameClient
from rimworld_agent.commands.command import Command
from rimworld_agent.orders import order_by_text


def add_arguments(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("pawn", help="Pawn id, such as Human300")
    parser.add_argument("target", help="Target thing id, such as Human45697")
    parser.add_argument("text", help="Part of the option label, such as feed or rescue")
    parser.add_argument(
        "--queue",
        action="store_true",
        help="Do it after the current job instead of now.",
    )


def run(arguments: argparse.Namespace, client: GameClient) -> None:
    result = order_by_text(
        client, arguments.pawn, arguments.target, arguments.text, arguments.queue
    )
    print(json.dumps(result, indent=1))


ORDER = Command(
    name="order",
    help="Give a pawn the right-click order whose label contains TEXT.",
    add_arguments=add_arguments,
    run=run,
)
