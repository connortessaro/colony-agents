from dataclasses import dataclass

from rimworld_agent.client import GameRefused, GameServerError, NothingSent, ToolCaller
from rimworld_agent.game_facts import Cell, distance, is_person
from rimworld_agent.orders import order_by_text
from rimworld_agent.waits import wait_game_hours

MOVE_ORDER_TEXT = "go here"
STEP_SECONDS = 15


@dataclass(frozen=True)
class PawnNow:
    id: str
    x: int | None
    z: int | None
    health: int | None
    job: str
    downed: bool
    dead: bool

    @property
    def cell(self) -> Cell:
        if self.x is None or self.z is None:
            raise GameServerError(f"{self.id} has no cell on the map.")
        return (self.x, self.z)


@dataclass(frozen=True)
class MapPerson:
    id: str
    x: int
    z: int

    @property
    def cell(self) -> Cell:
        return (self.x, self.z)


def read_pawn_now(client: ToolCaller, pawn_id: str) -> PawnNow:
    pawn = client.call_tool("get_pawn", {"id": pawn_id})
    return PawnNow(
        id=pawn_id,
        x=pawn.get("x"),
        z=pawn.get("z"),
        health=pawn.get("health"),
        job=str(pawn.get("job")),
        downed=bool(pawn.get("downed")),
        dead=bool(pawn.get("dead")),
    )


def is_attacking(pawn: PawnNow) -> bool:
    return "attacking" in pawn.job


def is_moving(pawn: PawnNow) -> bool:
    return pawn.job == "moving."


def health_at_most(pawn: PawnNow, limit: int) -> bool:
    return pawn.health is not None and pawn.health <= limit


def hostile_people(client: ToolCaller) -> list[MapPerson]:
    things = (
        client.call_tool(
            "list_things", {"category": "pawn", "faction": "hostile", "summary": False}
        ).get("things")
        or []
    )
    return [
        MapPerson(id=thing["id"], x=thing["x"], z=thing["z"])
        for thing in things
        if is_person(thing)
    ]


def nearest(cell: Cell, people: list[MapPerson]) -> MapPerson:
    return min(people, key=lambda person: distance(person.cell, cell))


def give_order(client: ToolCaller, pawn_id: str, target: str | Cell, text: str) -> None:
    try:
        order_by_text(client, pawn_id, target, text)
    except (NothingSent, GameRefused) as refusal:
        print(f"{pawn_id} {text!r} was not done: {refusal}", flush=True)


def move_to(client: ToolCaller, pawn_id: str, cell: Cell) -> None:
    give_order(client, pawn_id, cell, MOVE_ORDER_TEXT)


def step_time(client: ToolCaller, hours: float) -> None:
    wait_game_hours(client, hours, max_seconds=STEP_SECONDS)
