import json
import sys
import tempfile
from pathlib import Path
from typing import Any

from rimworld_agent.area_map import COLONIST_MARK, read_area_map
from rimworld_agent.client import GameClient, load_tool_list, post_json_rpc
from rimworld_agent.pawn_facts import read_pawn_facts
from rimworld_agent.pawn_log import read_pawn_log
from rimworld_agent.read_game import read_game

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
    def __init__(self) -> None:
        self.recording: list[dict[str, Any]] = []

    def __call__(self, method: str, params: dict[str, Any], timeout_seconds: float) -> dict[str, Any]:
        tool = params["name"]
        args = params["arguments"]
        if tool in READ_ONLY_TOOLS or (tool, args.get("op")) in READ_ONLY_OPERATIONS:
            reply = post_json_rpc(method, params, timeout_seconds)
        elif tool == "set_speed":
            reply = NEVER_SENT_REPLY
        else:
            raise SystemExit(f"The recorder sends only read-only calls. Refused `{tool}`.")
        self.recording.append({"tool": tool, "args": args, "reply": reply})
        return reply


def record_state(client: GameClient) -> None:
    with tempfile.TemporaryDirectory() as empty_cache:
        read_game(client, nutrition_cache=Path(empty_cache) / "nutrition.json")


def record_map(client: GameClient, x: int, z: int, radius: int) -> None:
    area_map = read_area_map(client, x, z, radius)
    for pawn in area_map.pawns:
        if pawn.mark == COLONIST_MARK:
            client.call_tool("get_pawn", {"id": pawn.id})


def record_fight(client: GameClient, pawn_ids: list[str]) -> None:
    for pawn_id in pawn_ids:
        read_pawn_facts(client, pawn_id)


def record_log(client: GameClient, pawn_ids: list[str]) -> None:
    for pawn_id in pawn_ids:
        read_pawn_log(client, pawn_id, count=1000)


def main() -> None:
    transport = RecordingTransport()
    client = GameClient(load_tool_list(), transport)
    if sys.argv[1:2] == ["map"]:
        x, z, radius, output = int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4]), Path(sys.argv[5])
        record_map(client, x, z, radius)
    elif sys.argv[1:2] == ["fight"]:
        output = Path(sys.argv[4])
        record_fight(client, sys.argv[2:4])
    elif sys.argv[1:2] == ["log"]:
        output = Path(sys.argv[-1])
        record_log(client, sys.argv[2:-1])
    else:
        output = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("tests/fixtures/game_recording.json")
        record_state(client)
    output.write_text(json.dumps(transport.recording, indent=1) + "\n")
    print(f"Recorded {len(transport.recording)} calls to {output}")


if __name__ == "__main__":
    main()
