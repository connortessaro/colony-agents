import argparse

from rimworld_agent.cli import connect_to_game
from rimworld_agent.client import ToolCaller
from rimworld_agent.fight_steps import (
    give_order,
    health_at_most,
    hostile_people,
    is_attacking,
    move_to,
    nearest,
    read_pawn_now,
    step_time,
)
from rimworld_agent.game_facts import Cell, distance

RETREAT_CELLS = 7
RETURN_CELLS = 18
FIRE_CELLS = 28
FAR_CELLS = 45
LOW_HEALTH = 30
FAR_STEP_HOURS = 0.1
NEAR_STEP_HOURS = 0.02


def next_action(cells: float, retreating: bool) -> str:
    if retreating and cells > RETURN_CELLS:
        return "back to the door"
    if cells <= RETREAT_CELLS and not retreating:
        return "retreat inside"
    if RETREAT_CELLS < cells <= FIRE_CELLS and not retreating:
        return "fire"
    return "hold"


def door_defense(client: ToolCaller, pawn_id: str, door: Cell, safe_spot: Cell, steps: int) -> None:
    client.call_tool("draft", {"action": "draft", "ids": pawn_id})
    move_to(client, pawn_id, door)
    retreating = False
    for step in range(steps):
        foes = hostile_people(client)
        me = read_pawn_now(client, pawn_id)
        if not foes:
            print("no raiders left, hp", me.health, flush=True)
            return
        foe = nearest(me.cell, foes)
        cells = distance(foe.cell, me.cell)
        foe_health = read_pawn_now(client, foe.id).health
        action = next_action(cells, retreating)
        if action == "back to the door":
            retreating = False
            move_to(client, pawn_id, door)
        elif action == "retreat inside":
            retreating = True
            move_to(client, pawn_id, safe_spot)
        elif action == "fire" and not is_attacking(me):
            give_order(client, pawn_id, foe.id, "Fire at")
        print(step, "d", round(cells), "me", me.health, "foe", foe_health, action, "|", foe.x, foe.z, flush=True)
        if health_at_most(me, LOW_HEALTH) or "downed" in me.job:
            print(f"{pawn_id} DOWN", flush=True)
            return
        step_time(client, FAR_STEP_HOURS if cells > FAR_CELLS else NEAR_STEP_HOURS)


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Hold a door: shoot from the door, step inside when a raider comes close, and go back when it leaves."
    )
    parser.add_argument("pawn", help="Your colonist's id, such as Human997")
    parser.add_argument("door_x", type=int, help="Door cell x")
    parser.add_argument("door_z", type=int, help="Door cell z")
    parser.add_argument("safe_x", type=int, help="Cell x inside the room")
    parser.add_argument("safe_z", type=int, help="Cell z inside the room")
    parser.add_argument("steps", type=int, help="How many steps")
    arguments = parser.parse_args()
    door_defense(
        connect_to_game(),
        arguments.pawn,
        (arguments.door_x, arguments.door_z),
        (arguments.safe_x, arguments.safe_z),
        arguments.steps,
    )


if __name__ == "__main__":
    main()
