import argparse

from rimworld_agent.client import GameClient
from rimworld_agent.commands.command import Command
from rimworld_agent.problems import find_problems
from rimworld_agent.read_game import read_game
from rimworld_agent.state_text import format_state


def print_state(client: GameClient) -> None:
    snapshot = read_game(client)
    print(format_state(snapshot, find_problems(snapshot)))


def add_arguments(parser: argparse.ArgumentParser) -> None:
    pass


def run(arguments: argparse.Namespace, client: GameClient) -> None:
    print_state(client)


STATE = Command(
    name="state",
    help="Pause the game and print colonists, rooms and ranked problems with fixes.",
    add_arguments=add_arguments,
    run=run,
)
