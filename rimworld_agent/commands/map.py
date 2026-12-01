import argparse
import json

from rimworld_agent.area_map import area_map_json, format_area_map, read_area_map
from rimworld_agent.client import GameClient
from rimworld_agent.commands.command import Command


def add_arguments(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("x", type=int, help="Center cell x")
    parser.add_argument("z", type=int, help="Center cell z")
    parser.add_argument("radius", type=int, nargs="?", default=6, help="Cells from the center to each edge, default 6")
    parser.add_argument("--json", action="store_true", help="Print the map as JSON.")


def run(arguments: argparse.Namespace, client: GameClient) -> None:
    area_map = read_area_map(client, arguments.x, arguments.z, arguments.radius)
    if arguments.json:
        print(json.dumps(area_map_json(area_map), indent=1))
    else:
        print(format_area_map(area_map))


MAP = Command(
    name="map",
    help="Print a text map around a cell with walls, doors, buildings and pawns, and say which side of each door is inside.",
    add_arguments=add_arguments,
    run=run,
)
