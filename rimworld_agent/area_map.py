import math
import re
from dataclasses import dataclass, replace
from typing import Any

from rimworld_agent.client import ToolCaller

WALL = "#"
DOOR = "+"
EMPTY = "."
RULER_STEP = 6
COLOR_TAG = re.compile(r"<color=[^>]*>.*?</color>")
IN_VIEW_COUNT = re.compile(r" — \d+ in view$")

COLONIST_MARK = "@"
HOSTILE_MARK = "!"
OTHER_PERSON_MARK = "%"
ANIMAL_MARK = "&"
PAWN_MARK_NAMES = {
    COLONIST_MARK: "colonist",
    HOSTILE_MARK: "hostile",
    OTHER_PERSON_MARK: "other person",
    ANIMAL_MARK: "animal",
}
MARKS_LISTED_WHEN_NOT_DRAWN = {COLONIST_MARK, HOSTILE_MARK}
MARKS_LOWEST_FIRST = (ANIMAL_MARK, OTHER_PERSON_MARK, COLONIST_MARK, HOSTILE_MARK)

Cell = tuple[int, int]


@dataclass(frozen=True)
class MapPawn:
    mark: str
    id: str
    name: str
    x: int
    z: int
    drafted: bool
    downed: bool
    drawn: bool
    nearest_colonist: str | None = None
    nearest_colonist_cells: int | None = None


@dataclass(frozen=True)
class Door:
    x: int
    z: int
    inside: Cell | None
    outside: Cell | None


@dataclass(frozen=True)
class AreaMap:
    center: Cell
    radius: int
    first_x: int
    top_z: int
    building_rows: tuple[str, ...]
    legend: dict[str, str]
    pawns: tuple[MapPawn, ...]
    doors: tuple[Door, ...]

    @property
    def last_x(self) -> int:
        return self.first_x + len(self.building_rows[0]) - 1

    @property
    def bottom_z(self) -> int:
        return self.top_z - len(self.building_rows) + 1

    def contains(self, x: int, z: int) -> bool:
        return self.first_x <= x <= self.last_x and self.bottom_z <= z <= self.top_z

    def building_at(self, x: int, z: int) -> str | None:
        if not self.contains(x, z):
            return None
        return self.building_rows[self.top_z - z][x - self.first_x]

    def mark_at(self, x: int, z: int) -> str | None:
        marks_here = {
            pawn.mark
            for pawn in self.pawns
            if pawn.drawn and (pawn.x, pawn.z) == (x, z)
        }
        for mark in reversed(MARKS_LOWEST_FIRST):
            if mark in marks_here:
                return mark
        return self.building_at(x, z)

    @property
    def rows(self) -> tuple[str, ...]:
        return tuple(
            "".join(
                self.mark_at(x, z) or EMPTY
                for x in range(self.first_x, self.last_x + 1)
            )
            for z in range(self.top_z, self.bottom_z - 1, -1)
        )


def pawn_mark(thing: dict[str, Any], colonist_ids: set[str]) -> str:
    if thing.get("hostile"):
        return HOSTILE_MARK
    if thing["id"] in colonist_ids:
        return COLONIST_MARK
    if thing.get("def") == "Human":
        return OTHER_PERSON_MARK
    return ANIMAL_MARK


def pawn_name(thing: dict[str, Any], colonist_names: dict[str, str]) -> str:
    if thing["id"] in colonist_names:
        return colonist_names[thing["id"]]
    return COLOR_TAG.sub("", thing.get("label") or thing["id"]).strip()


def cells_between(first: MapPawn, second: MapPawn) -> int:
    return round(math.dist((first.x, first.z), (second.x, second.z)))


def with_nearest_colonist(pawn: MapPawn, colonists: list[MapPawn]) -> MapPawn:
    if pawn.mark != HOSTILE_MARK or not colonists:
        return pawn
    nearest = min(colonists, key=lambda colonist: cells_between(pawn, colonist))
    return replace(pawn, nearest_colonist=nearest.name, nearest_colonist_cells=cells_between(pawn, nearest))


def door_side_cells(area_map: AreaMap, x: int, z: int) -> tuple[Cell, Cell]:
    if WALL in (area_map.building_at(x - 1, z), area_map.building_at(x + 1, z)):
        return (x, z + 1), (x, z - 1)
    return (x - 1, z), (x + 1, z)


def read_door(client: ToolCaller, area_map: AreaMap, x: int, z: int) -> Door:
    first, second = door_side_cells(area_map, x, z)
    first_outdoors = client.call_tool("get_room", {"x": first[0], "z": first[1]})[
        "outdoors"
    ]
    second_outdoors = client.call_tool("get_room", {"x": second[0], "z": second[1]})[
        "outdoors"
    ]
    if first_outdoors == second_outdoors:
        return Door(x=x, z=z, inside=None, outside=None)
    if first_outdoors:
        return Door(x=x, z=z, inside=second, outside=first)
    return Door(x=x, z=z, inside=first, outside=second)


def read_area_map(
    client: ToolCaller, center_x: int, center_z: int, radius: int
) -> AreaMap:
    area = client.call_tool(
        "get_area",
        {
            "minX": center_x - radius,
            "minZ": center_z - radius,
            "maxX": center_x + radius,
            "maxZ": center_z + radius,
            "render": "ascii",
            "layer": "buildings",
            "scale": 1,
        },
    )
    colonist_names = {
        colonist["id"]: colonist["name"]
        for colonist in client.call_tool("list_colonists", {}).get("colonists") or []
    }
    things = (
        client.call_tool(
            "list_things",
            {"category": "pawn", "nearX": center_x, "nearZ": center_z, "limit": 1000},
        ).get("things")
        or []
    )

    buildings_only = AreaMap(
        center=(center_x, center_z),
        radius=radius,
        first_x=area["bounds"]["minX"],
        top_z=area["bounds"]["maxZ"],
        building_rows=tuple(area["grid"]),
        legend={
            mark: IN_VIEW_COUNT.sub("", label) for mark, label in area["legend"].items()
        },
        pawns=(),
        doors=(),
    )

    pawns = [
        MapPawn(
            mark=pawn_mark(thing, set(colonist_names)),
            id=thing["id"],
            name=pawn_name(thing, colonist_names),
            x=thing["x"],
            z=thing["z"],
            drafted=bool(thing.get("drafted")),
            downed=bool(thing.get("downed")),
            drawn=buildings_only.contains(thing["x"], thing["z"]),
        )
        for thing in things
        if not thing.get("dead")
    ]
    colonists = [pawn for pawn in pawns if pawn.mark == COLONIST_MARK]
    shown_pawns = tuple(
        with_nearest_colonist(pawn, colonists)
        for pawn in pawns
        if pawn.drawn or pawn.mark in MARKS_LISTED_WHEN_NOT_DRAWN
    )

    door_cells = [
        (x, z)
        for z in range(buildings_only.top_z, buildings_only.bottom_z - 1, -1)
        for x in range(buildings_only.first_x, buildings_only.last_x + 1)
        if buildings_only.building_at(x, z) == DOOR
    ]
    doors = tuple(read_door(client, buildings_only, x, z) for x, z in door_cells)

    return replace(buildings_only, pawns=shown_pawns, doors=doors)


def compass_direction(from_cell: Cell, to_cell: Cell) -> str:
    north_south = (
        "north"
        if to_cell[1] > from_cell[1]
        else "south"
        if to_cell[1] < from_cell[1]
        else ""
    )
    east_west = (
        "east"
        if to_cell[0] > from_cell[0]
        else "west"
        if to_cell[0] < from_cell[0]
        else ""
    )
    return "-".join(part for part in (north_south, east_west) if part)


def describe_pawn(area_map: AreaMap, pawn: MapPawn) -> str:
    parts = [f"  {pawn.mark} {pawn.name} ({pawn.id}) at {pawn.x},{pawn.z}"]
    if pawn.drafted:
        parts.append("drafted")
    if pawn.downed:
        parts.append("downed")
    if pawn.nearest_colonist is not None:
        parts.append(
            f"{pawn.nearest_colonist_cells} cells from {pawn.nearest_colonist}"
        )
    if not pawn.drawn:
        parts.append(
            f"off this map to the {compass_direction(area_map.center, (pawn.x, pawn.z))}"
        )
    return ", ".join(parts)


def describe_door_side(
    area_map: AreaMap, door: Door, side_name: str, cell: Cell
) -> str:
    direction = compass_direction((door.x, door.z), cell)
    building = area_map.building_at(*cell)
    what_is_there = (
        ""
        if building in (None, EMPTY)
        else f", with a {area_map.legend.get(building, building)}"
    )
    return f"{side_name} is {direction} at {cell[0]},{cell[1]}{what_is_there}."


def describe_door(area_map: AreaMap, door: Door) -> str:
    if door.inside is None or door.outside is None:
        return f"  door {door.x},{door.z}: both sides are rooms, or both are outdoors, so it has no inside."
    inside = describe_door_side(area_map, door, "inside", door.inside)
    outside = describe_door_side(area_map, door, "Outside", door.outside)
    return f"  door {door.x},{door.z}: {inside} {outside}"


def format_ruler(area_map: AreaMap, row_prefix_width: int) -> str:
    ruler = list(" " * (row_prefix_width + len(area_map.building_rows[0]) + 3))
    ruler[row_prefix_width - 2] = "x"
    for x in range(area_map.first_x, area_map.last_x + 1, RULER_STEP):
        column = row_prefix_width + x - area_map.first_x
        ruler[column : column + len(str(x))] = str(x)
    return "".join(ruler).rstrip()


def map_legend(area_map: AreaMap) -> dict[str, str]:
    legend = {mark: label for mark, label in area_map.legend.items() if mark != EMPTY}
    marks_in_view = {pawn.mark for pawn in area_map.pawns if pawn.drawn}
    for mark in MARKS_LOWEST_FIRST[::-1]:
        if mark in marks_in_view:
            legend[mark] = PAWN_MARK_NAMES[mark]
    return legend


def format_area_map(area_map: AreaMap) -> str:
    center_x, center_z = area_map.center
    row_prefix_width = 10
    lines = [
        f"Map around {center_x},{center_z}, radius {area_map.radius}. North is up.",
        format_ruler(area_map, row_prefix_width),
    ]
    for z, row in zip(range(area_map.top_z, area_map.bottom_z - 1, -1), area_map.rows):
        lines.append(f"  z {z:>3}   {row}")
    lines.append("")
    lines.append(
        "Legend: "
        + ", ".join(f"{mark} {label}" for mark, label in map_legend(area_map).items())
    )
    lines.append("Pawns:")
    lines.extend(describe_pawn(area_map, pawn) for pawn in area_map.pawns)
    if not area_map.pawns:
        lines.append("  none")
    lines.append("Doors:")
    lines.extend(describe_door(area_map, door) for door in area_map.doors)
    if not area_map.doors:
        lines.append("  none")
    return "\n".join(lines)


def cell_json(cell: Cell | None) -> dict[str, int] | None:
    return None if cell is None else {"x": cell[0], "z": cell[1]}


def pawn_json(pawn: MapPawn) -> dict[str, Any]:
    reply: dict[str, Any] = {
        "mark": pawn.mark,
        "id": pawn.id,
        "name": pawn.name,
        "x": pawn.x,
        "z": pawn.z,
        "drafted": pawn.drafted,
        "downed": pawn.downed,
        "drawn": pawn.drawn,
    }
    if pawn.nearest_colonist_cells is not None:
        reply["nearestColonistCells"] = pawn.nearest_colonist_cells
    return reply


def area_map_json(area_map: AreaMap) -> dict[str, Any]:
    return {
        "center": cell_json(area_map.center),
        "radius": area_map.radius,
        "firstX": area_map.first_x,
        "rows": [
            {"z": z, "cells": row}
            for z, row in zip(
                range(area_map.top_z, area_map.bottom_z - 1, -1), area_map.rows
            )
        ],
        "legend": map_legend(area_map),
        "pawns": [pawn_json(pawn) for pawn in area_map.pawns],
        "doors": [
            {
                "x": door.x,
                "z": door.z,
                "inside": cell_json(door.inside),
                "outside": cell_json(door.outside),
            }
            for door in area_map.doors
        ],
    }
