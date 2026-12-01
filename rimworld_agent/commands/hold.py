import argparse
import json
import sys

from rimworld_agent import hold
from rimworld_agent.client import GameClient
from rimworld_agent.commands.command import Command


def add_arguments(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("pawn", help="Colonist id, such as Human997")
    parser.add_argument("corners", type=int, nargs="*", help="minX minZ maxX maxZ")
    parser.add_argument("--off", action="store_true", help="Unassign and delete the hold area and restore the earlier hostility response.")


def run(arguments: argparse.Namespace, client: GameClient) -> None:
    if arguments.off == bool(arguments.corners) or (
        arguments.corners and len(arguments.corners) != 4
    ):
        print(
            "Give four corner numbers, minX minZ maxX maxZ, or --off alone. Nothing was sent to the game.",
            file=sys.stderr,
        )
        sys.exit(2)
    if arguments.off:
        result = hold.release_pawn(client, arguments.pawn, hold.HOLDS_FILE)
    else:
        result = hold.hold_pawn(
            client, arguments.pawn, hold.Rectangle(*arguments.corners), hold.HOLDS_FILE
        )
    print(json.dumps(result, indent=1))


HOLD = Command(
    name="hold",
    help="Keep an undrafted colonist inside a rectangle: make the area hold-PAWN_ID, assign it, and set the hostility response to Flee. --off undoes all three.",
    add_arguments=add_arguments,
    run=run,
)
