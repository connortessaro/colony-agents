import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any

from rimworld_agent.client import CACHE_DIR, ToolCaller

HOLDS_FILE = CACHE_DIR / "holds.json"
HOLD_RESPONSE = "Flee"
HOLD_AREA_PREFIX = "hold-"


@dataclass(frozen=True)
class Rectangle:
    x1: int
    z1: int
    x2: int
    z2: int

    def corners(self) -> dict[str, int]:
        return {
            "minX": min(self.x1, self.x2),
            "minZ": min(self.z1, self.z2),
            "maxX": max(self.x1, self.x2),
            "maxZ": max(self.z1, self.z2),
        }


def hold_area_label(pawn_id: str) -> str:
    return f"{HOLD_AREA_PREFIX}{pawn_id}"


def read_hold_areas(client: ToolCaller) -> dict[str, int]:
    areas = client.call_tool("manage_area", {"op": "list"}).get("areas") or []
    return {
        area["label"]: area.get("cells") or 0
        for area in areas
        if area["label"].startswith(HOLD_AREA_PREFIX)
    }


def read_earlier_responses(holds_file: Path) -> dict[str, str]:
    if not holds_file.exists():
        return {}
    return json.loads(holds_file.read_text())


def write_earlier_responses(holds_file: Path, responses: dict[str, str]) -> None:
    holds_file.parent.mkdir(exist_ok=True)
    holds_file.write_text(json.dumps(responses, indent=1, sort_keys=True))


def hold_pawn(
    client: ToolCaller, pawn_id: str, rectangle: Rectangle, holds_file: Path
) -> dict[str, Any]:
    label = hold_area_label(pawn_id)
    response_now = client.call_tool("get_pawn", {"id": pawn_id}).get(
        "hostilityResponse"
    )

    if label in read_hold_areas(client):
        client.call_tool("manage_area", {"op": "clear", "area": label})
        painted = client.call_tool(
            "manage_area", {"op": "paint", "area": label, **rectangle.corners()}
        )
    else:
        painted = client.call_tool(
            "manage_area", {"op": "create", "label": label, **rectangle.corners()}
        )
    client.call_tool("set_allowed_area", {"id": pawn_id, "area": label})
    client.call_tool(
        "set_hostility_response", {"id": pawn_id, "response": HOLD_RESPONSE}
    )

    earlier_responses = read_earlier_responses(holds_file)
    if pawn_id not in earlier_responses and response_now is not None:
        earlier_responses[pawn_id] = response_now
        write_earlier_responses(holds_file, earlier_responses)

    return {
        "ok": True,
        "held": pawn_id,
        "area": label,
        **rectangle.corners(),
        "cells": painted.get("areaCellsAfter", painted.get("cellsAffected")),
        "hostilityResponse": HOLD_RESPONSE,
        "earlierHostilityResponse": earlier_responses.get(pawn_id),
    }


def release_pawn(client: ToolCaller, pawn_id: str, holds_file: Path) -> dict[str, Any]:
    label = hold_area_label(pawn_id)
    client.call_tool("set_allowed_area", {"id": pawn_id, "area": "unrestricted"})
    area_deleted = label in read_hold_areas(client)
    if area_deleted:
        client.call_tool(
            "manage_area", {"op": "delete", "area": label, "confirm": True}
        )

    earlier_responses = read_earlier_responses(holds_file)
    earlier = earlier_responses.pop(pawn_id, None)
    reply: dict[str, Any] = {
        "ok": True,
        "released": pawn_id,
        "allowedArea": "unrestricted",
        "areaDeleted": label if area_deleted else None,
        "hostilityResponse": earlier,
    }
    if earlier is None:
        reply["note"] = (
            "rw hold has no record of the hostility response from before the hold, so it stays as it is."
        )
        return reply
    client.call_tool("set_hostility_response", {"id": pawn_id, "response": earlier})
    write_earlier_responses(holds_file, earlier_responses)
    return reply
