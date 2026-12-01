import argparse
import json

from rimworld_agent.client import GameClient
from rimworld_agent.commands.command import Command


def add_arguments(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("tool")
    parser.add_argument("args", nargs="?", default="{}", help="JSON object of arguments")


def run(arguments: argparse.Namespace, client: GameClient) -> None:
    try:
        tool_args = json.loads(arguments.args)
    except json.JSONDecodeError as error:
        raise SystemExit(f"The arguments are not valid JSON: {error}") from error
    if not isinstance(tool_args, dict):
        raise SystemExit(
            'The arguments must be a JSON object, such as \'{"id": "Human300"}\'.'
        )
    result = client.call_tool(arguments.tool, tool_args)
    print(result if isinstance(result, str) else json.dumps(result, indent=1))


CALL = Command(
    name="call",
    help="Check the arguments against the tool schema, then call the tool.",
    add_arguments=add_arguments,
    run=run,
)
