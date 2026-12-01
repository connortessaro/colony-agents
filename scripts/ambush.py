import argparse

from rimworld_agent.cli import connect_to_game
from rimworld_agent.client import ToolCaller
from rimworld_agent.fight_steps import (
    give_order,
    health_at_most,
    hostile_people,
    nearest,
    read_pawn_now,
    step_time,
)
from rimworld_agent.game_facts import distance

FAR_CELLS = 70
WAIT_CELLS = 45
SWAP_CELLS = 3
LOW_HEALTH = 25
HUNGRY_FOOD_PERCENT = 20
FAR_STEP_HOURS = 0.1
NEAR_STEP_HOURS = 0.015


def next_action(cells: float, swapped: bool) -> str:
    if cells > WAIT_CELLS and not swapped:
        return "wait"
    if cells > SWAP_CELLS and not swapped:
        return "fire"
    if not swapped:
        return "swap to club"
    return "melee"


def step_hours_at(cells: float) -> float:
    return FAR_STEP_HOURS if cells > FAR_CELLS else NEAR_STEP_HOURS


def finish(client: ToolCaller, pawn_id: str) -> None:
    client.call_tool("draft", {"action": "undraft", "ids": pawn_id})
    needs = client.call_tool("get_pawn", {"id": pawn_id, "tab": "needs"}).get("needs") or []
    food_percent = {need["label"]: need["percent"] for need in needs}.get("Food", 100)
    if food_percent < HUNGRY_FOOD_PERCENT:
        rice = client.call_tool("list_things", {"category": "item", "defName": "RawRice", "summary": False}).get("things") or []
        if rice:
            give_order(client, pawn_id, rice[0]["id"], "Consume")
    else:
        give_order(client, pawn_id, pawn_id, "Prioritize tending")


def ambush(client: ToolCaller, pawn_id: str, club_id: str, steps: int) -> None:
    swapped = False
    step_hours = FAR_STEP_HOURS
    for step in range(steps):
        step_time(client, step_hours)
        me = read_pawn_now(client, pawn_id)
        foes = hostile_people(client)
        if not foes and swapped:
            print("fight over, hp", me.health, flush=True)
            return
        if not foes:
            continue
        foe = nearest(me.cell, foes)
        cells = distance(foe.cell, me.cell)
        foe_health = read_pawn_now(client, foe.id).health
        step_hours = step_hours_at(cells)
        action = next_action(cells, swapped)
        if action == "wait":
            continue
        if action == "fire":
            client.call_tool("draft", {"action": "draft", "ids": pawn_id})
            give_order(client, pawn_id, foe.id, "Fire at")
        elif action == "swap to club":
            print("swap to club, distance", round(cells), "foe hp", foe_health, "my hp", me.health, flush=True)
            give_order(client, pawn_id, club_id, "Equip")
            swapped = True
        else:
            give_order(client, pawn_id, foe.id, "Melee attack")
        print(step, "d", round(cells), "foe", foe_health, "me", me.health, me.job, flush=True)
        if health_at_most(me, LOW_HEALTH):
            print("LOW HP", flush=True)
            return


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Ambush a lone raider: shoot as it comes close, swap to a club at melee range, then fight in melee."
    )
    parser.add_argument("pawn", help="Your colonist's id, such as Human997")
    parser.add_argument("club", help="The club's id, lying next to the colonist")
    parser.add_argument("steps", type=int, help="How many steps")
    arguments = parser.parse_args()
    client = connect_to_game()
    ambush(client, arguments.pawn, arguments.club, arguments.steps)
    finish(client, arguments.pawn)


if __name__ == "__main__":
    main()
