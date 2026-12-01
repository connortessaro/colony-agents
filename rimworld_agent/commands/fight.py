import argparse
import json

from rimworld_agent.client import GameClient
from rimworld_agent.commands.command import Command
from rimworld_agent.pawn_facts import fight_json, format_fight, read_pawn_facts


def add_arguments(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("pawn", help="Pawn id, such as Human997")
    parser.add_argument("other", help="The other pawn's id")
    parser.add_argument("--json", action="store_true", help="Print the facts as JSON.")


def run(arguments: argparse.Namespace, client: GameClient) -> None:
    first = read_pawn_facts(client, arguments.pawn)
    second = read_pawn_facts(client, arguments.other)
    if arguments.json:
        print(json.dumps(fight_json(first, second), indent=1))
    else:
        print(format_fight(first, second))


FIGHT = Command(
    name="fight",
    help="Print two pawns' health, speed, bleeding, weapon and combat stats side by side, with where each number comes from.",
    add_arguments=add_arguments,
    run=run,
)
