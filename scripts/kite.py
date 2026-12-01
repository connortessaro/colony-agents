import argparse

from rimworld_agent.cli import connect_to_game
from rimworld_agent.client import ToolCaller
from rimworld_agent.fight_steps import (
    give_order,
    health_at_most,
    is_attacking,
    is_moving,
    move_to,
    read_pawn_now,
    step_time,
)
from rimworld_agent.game_facts import Cell, distance

SAFE_GAP = 11
SHOOT_GAP = 16
LOW_HEALTH = 35
STEP_HOURS = 0.02
APPROACH_OFFSET_X = 20


def next_mode(mode: str, cells: float, weapon_range: float) -> str:
    if cells > weapon_range:
        return "approach"
    if mode in ("run", "approach") and cells >= SHOOT_GAP:
        return "shoot"
    if mode == "shoot" and cells <= SAFE_GAP:
        return "run"
    return mode


def kite(
    client: ToolCaller, pawn_id: str, raider_id: str, run_cell: Cell, steps: int, weapon_range: float
) -> None:
    client.call_tool("draft", {"action": "draft", "ids": pawn_id})
    mode = "run"
    last_mode = ""
    for step in range(steps):
        me = read_pawn_now(client, pawn_id)
        foe = read_pawn_now(client, raider_id)
        if foe.dead or foe.downed:
            print("raider out", foe.job, "my hp", me.health, flush=True)
            return
        cells = distance(foe.cell, me.cell)
        if health_at_most(me, LOW_HEALTH) or me.downed:
            print(f"{pawn_id} LOW", me.health, flush=True)
            return
        mode = next_mode(mode, cells, weapon_range)
        if mode == "run" and (not is_moving(me) or last_mode != "run"):
            move_to(client, pawn_id, run_cell)
        elif mode == "approach" and (not is_moving(me) or last_mode != "approach"):
            move_to(client, pawn_id, (foe.cell[0] - APPROACH_OFFSET_X, foe.cell[1]))
        elif mode == "shoot" and not is_attacking(me):
            give_order(client, pawn_id, raider_id, "Fire at")
        last_mode = mode
        print(step, mode, "d", round(cells), "me", me.health, "foe", foe.health, flush=True)
        step_time(client, STEP_HOURS)


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Kite a raider with a bow: approach to weapon range, shoot, and run to a cell when the raider comes close."
    )
    parser.add_argument("pawn", help="Your colonist's id, such as Human997")
    parser.add_argument("raider", help="The raider's id")
    parser.add_argument("run_x", type=int, help="Cell x to run to")
    parser.add_argument("run_z", type=int, help="Cell z to run to")
    parser.add_argument("steps", type=int, help="How many steps of 0.02 game hours")
    parser.add_argument("--weapon-range", type=float, required=True, help="Range of the colonist's weapon in cells, from its info card")
    arguments = parser.parse_args()
    kite(
        connect_to_game(),
        arguments.pawn,
        arguments.raider,
        (arguments.run_x, arguments.run_z),
        arguments.steps,
        arguments.weapon_range,
    )


if __name__ == "__main__":
    main()
