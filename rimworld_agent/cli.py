import argparse
import json
import sys
from collections.abc import Callable

from rimworld_agent.client import (
    GameClient,
    GameRefused,
    GameServerError,
    RefusedCall,
    load_tool_list,
)
from rimworld_agent.commands import ALL_COMMANDS
from rimworld_agent.orders import OrderNotChosen


def connect_to_game() -> GameClient:
    return GameClient(load_tool_list())


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="rw", description="Read RimWorld state and make checked game tool calls."
    )
    subcommands = parser.add_subparsers(dest="command", required=True)
    for command in ALL_COMMANDS:
        command_parser = subcommands.add_parser(command.name, help=command.help)
        command.add_arguments(command_parser)
        command_parser.set_defaults(run=command.run)
    return parser


def main(
    argv: list[str] | None = None,
    make_client: Callable[[], GameClient] = connect_to_game,
) -> None:
    arguments = build_parser().parse_args(argv)
    try:
        arguments.run(arguments, make_client())
    except RefusedCall as refused:
        print(
            f"Refused the `{refused.tool_name}` call. Nothing was sent to the game.",
            file=sys.stderr,
        )
        for problem in refused.problems:
            print(f"  {problem}", file=sys.stderr)
        print(
            f"See the arguments with: uv run rw tools {refused.tool_name}",
            file=sys.stderr,
        )
        sys.exit(2)
    except OrderNotChosen as not_chosen:
        print(not_chosen, file=sys.stderr)
        sys.exit(2)
    except GameRefused as refused:
        print(refused, file=sys.stderr)
        print(json.dumps(refused.reply, indent=1), file=sys.stderr)
        sys.exit(1)
    except GameServerError as error:
        print(error, file=sys.stderr)
        sys.exit(1)
