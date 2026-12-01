import argparse
import json
import tempfile
from pathlib import Path
from typing import Any

from rimworld_agent.area_map import COLONIST_MARK, read_area_map
from rimworld_agent.client import GameClient, Transport, load_tool_list, post_json_rpc
from rimworld_agent.pawn_facts import read_pawn_facts
from rimworld_agent.pawn_log import read_pawn_log
from rimworld_agent.read_game import read_game

DEFAULT_STATE_FIXTURE = Path("tests/fixtures/game_recording.json")
READ_ONLY_TOOLS = {
    "get_status",
    "get_conditions",
    "list_colonists",
    "get_pawn",
    "room_graph",
    "get_resource_readout",
    "list_things",
    "inspect_thing",
    "list_unmanaged_items",
    "get_info_card",
    "get_area",
    "get_room",
    "list_power_grids",
    "get_alerts",
    "list_wildlife",
    "list_windows",
}
READ_ONLY_OPERATIONS = {("manage_area", "list")}
NEVER_SENT_REPLY = {
    "result": {
        "content": [
            {"type": "text", "text": json.dumps({"ok": True, "note": "answered by the recorder, never sent"})}
        ]
    }
}


class RecordingTransport:
    def __init__(self, send: Transport = post_json_rpc) -> None:
        self.send = send
        self.recording: list[dict[str, Any]] = []

    def __call__(self, method: str, params: dict[str, Any], timeout_seconds: float) -> dict[str, Any]:
        tool = params["name"]
        args = params["arguments"]
        if tool in READ_ONLY_TOOLS or (tool, args.get("op")) in READ_ONLY_OPERATIONS:
            reply = self.send(method, params, timeout_seconds)
        elif tool == "set_speed":
            reply = NEVER_SENT_REPLY
        else:
            raise SystemExit(f"The recorder sends only read-only calls. Refused `{tool}`.")
        self.recording.append({"tool": tool, "args": args, "reply": reply})
        return reply


def record_state(arguments: argparse.Namespace, client: GameClient) -> None:
    with tempfile.TemporaryDirectory() as empty_cache:
        read_game(client, nutrition_cache=Path(empty_cache) / "nutrition.json")


def record_map(arguments: argparse.Namespace, client: GameClient) -> None:
    area_map = read_area_map(client, arguments.x, arguments.z, arguments.radius)
    for pawn in area_map.pawns:
        if pawn.mark == COLONIST_MARK:
            client.call_tool("get_pawn", {"id": pawn.id})


def record_fight(arguments: argparse.Namespace, client: GameClient) -> None:
    for pawn_id in (arguments.pawn, arguments.other):
        read_pawn_facts(client, pawn_id)


def record_log(arguments: argparse.Namespace, client: GameClient) -> None:
    for pawn_id in arguments.pawns:
        read_pawn_log(client, pawn_id, count=1000)


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Record the replies of read-only game calls into a fixture file for the tests."
    )
    modes = parser.add_subparsers(dest="mode", required=True)

    state = modes.add_parser("state", help="Record what rw state reads.")
    state.add_argument("--out", type=Path, default=DEFAULT_STATE_FIXTURE, help=f"Fixture file, default {DEFAULT_STATE_FIXTURE}")
    state.set_defaults(record=record_state)

    area_map = modes.add_parser("map", help="Record what rw map reads.")
    area_map.add_argument("x", type=int)
    area_map.add_argument("z", type=int)
    area_map.add_argument("radius", type=int)
    area_map.add_argument("--out", type=Path, required=True, help="Fixture file")
    area_map.set_defaults(record=record_map)

    fight = modes.add_parser("fight", help="Record what rw fight reads.")
    fight.add_argument("pawn")
    fight.add_argument("other")
    fight.add_argument("--out", type=Path, required=True, help="Fixture file")
    fight.set_defaults(record=record_fight)

    log = modes.add_parser("log", help="Record what rw log reads.")
    log.add_argument("pawns", nargs="+")
    log.add_argument("--out", type=Path, required=True, help="Fixture file")
    log.set_defaults(record=record_log)
    return parser


def main() -> None:
    arguments = build_parser().parse_args()
    transport = RecordingTransport()
    arguments.record(arguments, GameClient(load_tool_list(), transport))
    arguments.out.write_text(json.dumps(transport.recording, indent=1) + "\n")
    print(f"Recorded {len(transport.recording)} calls to {arguments.out}")


if __name__ == "__main__":
    main()
