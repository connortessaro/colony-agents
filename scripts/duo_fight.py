import argparse

from rimworld_agent.cli import connect_to_game
from rimworld_agent.client import ToolCaller
from rimworld_agent.fight_steps import (
    give_order,
    health_at_most,
    is_attacking,
    move_to,
    read_pawn_now,
    step_time,
)
from rimworld_agent.game_facts import distance

STAND_OFF = 18
CHARGE_EXTRA_CELLS = 6
MELEE_REACH = 2
LOW_HEALTH = 35
STEP_HOURS = 0.02


def shooter_action(shooter_cells: float, weapon_range: float) -> str:
    return "approach" if shooter_cells > weapon_range else "fire"


def fighter_action(fighter_cells: float, shooter_cells: float, weapon_range: float) -> str:
    if fighter_cells > MELEE_REACH and shooter_cells <= weapon_range + CHARGE_EXTRA_CELLS:
        return "charge"
    return "wait"


def duo_fight(
    client: ToolCaller, shooter_id: str, fighter_id: str, target_id: str, steps: int, weapon_range: float
) -> None:
    client.call_tool("draft", {"action": "draft", "ids": f"{shooter_id},{fighter_id}"})
    for step in range(steps):
        foe = read_pawn_now(client, target_id)
        shooter = read_pawn_now(client, shooter_id)
        fighter = read_pawn_now(client, fighter_id)
        if foe.dead or foe.downed:
            print("target out, job", foe.job, "hp", shooter.health, fighter.health, flush=True)
            return
        if health_at_most(shooter, LOW_HEALTH) or health_at_most(fighter, LOW_HEALTH):
            print("COLONIST LOW", shooter.health, fighter.health, flush=True)
            return
        shooter_cells = distance(foe.cell, shooter.cell)
        fighter_cells = distance(foe.cell, fighter.cell)
        shooter_does = shooter_action(shooter_cells, weapon_range)
        if shooter_does == "approach":
            move_to(client, shooter_id, (foe.cell[0], foe.cell[1] - STAND_OFF))
        elif not is_attacking(shooter):
            give_order(client, shooter_id, target_id, "Fire at")
        fighter_does = fighter_action(fighter_cells, shooter_cells, weapon_range)
        if fighter_does == "charge" and not is_attacking(fighter):
            give_order(client, fighter_id, target_id, "Melee attack")
        print(
            step, "shooter", shooter_does, round(shooter_cells), "fighter", fighter_does, round(fighter_cells),
            "foe", foe.health, "me", shooter.health, fighter.health, flush=True,
        )
        step_time(client, STEP_HOURS)


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Fight one target with two colonists: a shooter keeps weapon range, a fighter charges into melee."
    )
    parser.add_argument("shooter", help="The shooter's id, such as Human997")
    parser.add_argument("fighter", help="The melee fighter's id")
    parser.add_argument("target", help="The target's id")
    parser.add_argument("steps", type=int, help="How many steps of 0.02 game hours")
    parser.add_argument("--weapon-range", type=float, required=True, help="Range of the shooter's weapon in cells, from its info card")
    arguments = parser.parse_args()
    duo_fight(
        connect_to_game(),
        arguments.shooter,
        arguments.fighter,
        arguments.target,
        arguments.steps,
        arguments.weapon_range,
    )


if __name__ == "__main__":
    main()
