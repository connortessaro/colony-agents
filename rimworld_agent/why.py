from dataclasses import dataclass
from typing import Any

from rimworld_agent.area_map import COLOR_TAG
from rimworld_agent.client import ToolCaller
from rimworld_agent.hold import hold_area_label, read_hold_areas
from rimworld_agent.pawn_log import log_call, read_log_lines

RECENT_LOG_COUNT = 5
UNKNOWN_FACTS = {
    "allowedArea": "No server tool reads a colonist's allowed area. holdArea shows the area that rw hold made.",
    "workPriorities": "No server tool reads work priorities. Open the Work tab in the game to see them.",
    "jobSource": "The server does not say which part of RimWorld's job logic picked the job.",
}


@dataclass(frozen=True)
class NearbyHostile:
    id: str
    name: str
    cells: int


@dataclass(frozen=True)
class PawnWhy:
    id: str
    name: str
    job: str | None
    drafted: bool
    hostility_response: str | None
    hold_area_cells: int | None
    nearest_hostile: NearbyHostile | None
    recent_log: tuple[str, ...]

    def warnings(self) -> list[str]:
        hostile = self.nearest_hostile
        if hostile is None or self.drafted:
            return []
        warnings: list[str] = []
        if not self.hold_area_cells:
            warnings.append(
                f"Hostile {hostile.name} is {hostile.cells} cells away and {self.name} is undrafted with no hold area."
            )
        if self.hostility_response == "Attack":
            warnings.append(
                f"{self.name}'s hostility response is Attack, so {self.name} fights any hostile that comes close. rw hold sets it to Flee."
            )
        return warnings


def read_nearest_hostile(things: list[dict[str, Any]]) -> NearbyHostile | None:
    standing_hostiles = [
        thing
        for thing in things
        if thing.get("hostile") and not thing.get("downed") and not thing.get("dead")
    ]
    if not standing_hostiles:
        return None
    nearest = min(standing_hostiles, key=lambda thing: thing["distance"])
    return NearbyHostile(
        id=nearest["id"],
        name=COLOR_TAG.sub("", nearest.get("label") or nearest["id"]).strip(),
        cells=nearest["distance"],
    )


def read_why(client: ToolCaller, pawn_id: str) -> PawnWhy:
    summary = client.call_tool("get_pawn", {"id": pawn_id})
    tool, args = log_call(pawn_id)
    log_lines = read_log_lines(client.call_tool(tool, args))
    things = (
        client.call_tool(
            "list_things", {"category": "pawn", "nearId": pawn_id, "limit": 1000}
        ).get("things")
        or []
    )
    hold_areas = read_hold_areas(client)
    pawn_on_map = next((thing for thing in things if thing["id"] == pawn_id), {})
    return PawnWhy(
        id=pawn_id,
        name=summary.get("name") or pawn_id,
        job=summary.get("job"),
        drafted=bool(pawn_on_map.get("drafted")),
        hostility_response=summary.get("hostilityResponse"),
        hold_area_cells=hold_areas.get(hold_area_label(pawn_id)),
        nearest_hostile=read_nearest_hostile(things),
        recent_log=tuple(line.text for line in log_lines[:RECENT_LOG_COUNT]),
    )


def why_json(why: PawnWhy) -> dict[str, Any]:
    hostile = why.nearest_hostile
    return {
        "id": why.id,
        "name": why.name,
        "job": why.job,
        "drafted": why.drafted,
        "hostilityResponse": why.hostility_response,
        "holdArea": None
        if why.hold_area_cells is None
        else {"label": hold_area_label(why.id), "cells": why.hold_area_cells},
        "nearestHostile": None
        if hostile is None
        else {"id": hostile.id, "name": hostile.name, "cells": hostile.cells},
        "recentLog": list(why.recent_log),
        "allowedArea": None,
        "workPriorities": None,
        "jobSource": None,
        "warnings": why.warnings(),
        "unknown": UNKNOWN_FACTS,
    }


def format_why(why: PawnWhy) -> str:
    hostile = why.nearest_hostile
    hold_area = (
        "none"
        if why.hold_area_cells is None
        else f"{hold_area_label(why.id)}, {why.hold_area_cells} cells"
    )
    lines = [
        f"{why.name} ({why.id})",
        f"  job: {why.job or 'none'}",
        f"  drafted: {'yes' if why.drafted else 'no'}",
        f"  hostility response: {why.hostility_response or 'unknown'}",
        f"  hold area: {hold_area}",
        f"  nearest hostile: {'none' if hostile is None else f'{hostile.name} ({hostile.id}), {hostile.cells} cells away'}",
        "Recent log, newest first:",
    ]
    lines.extend(f"  {text}" for text in why.recent_log)
    if not why.recent_log:
        lines.append("  none")
    warnings = why.warnings()
    if warnings:
        lines.append("Warnings:")
        lines.extend(f"  {warning}" for warning in warnings)
    lines.append("Not shown, because the server does not send them:")
    lines.extend(f"  {key}: {reason}" for key, reason in UNKNOWN_FACTS.items())
    return "\n".join(lines)
