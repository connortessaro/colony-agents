import argparse
import json
from datetime import datetime

from rimworld_agent.client import GameClient
from rimworld_agent.commands.command import Command
from rimworld_agent.saves import save_and_check


def add_arguments(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("name", help="Save file name, such as pre-raid-day44")


def run(arguments: argparse.Namespace, client: GameClient) -> None:
    print(json.dumps(save_and_check(client, arguments.name, datetime.now())))


SAVE = Command(
    name="save",
    help="Save the game under a new NAME, then check that the save file is new.",
    add_arguments=add_arguments,
    run=run,
)
