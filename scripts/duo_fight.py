import json
import math
import subprocess
import sys

SHOOTER = "Human997"
FIGHTER = "Human157724"
TARGET = sys.argv[1]
REPO = "/Users/tessaro/rimworld-agent"
BOW_RANGE = 22
STAND_OFF = 18


def game(tool, args):
    result = subprocess.run(
        ["uv", "run", "rw", "call", tool, json.dumps(args)],
        capture_output=True,
        text=True,
        cwd=REPO,
    )
    try:
        return json.loads(result.stdout)
    except Exception:
        return {}


def order(pawn, target, text):
    subprocess.run(
        ["uv", "run", "rw", "order", pawn, target, text],
        capture_output=True,
        text=True,
        cwd=REPO,
    )


game("draft", {"action": "draft", "ids": f"{SHOOTER},{FIGHTER}"})
for step in range(int(sys.argv[2])):
    foe = game("get_pawn", {"id": TARGET})
    shooter = game("get_pawn", {"id": SHOOTER})
    fighter = game("get_pawn", {"id": FIGHTER})
    if not foe or foe.get("dead") or foe.get("downed"):
        print("target out, job", foe.get("job"), "hp", shooter.get("health"), fighter.get("health"), flush=True)
        break
    if min(shooter.get("health", 100), fighter.get("health", 100)) <= 35:
        print("COLONIST LOW", shooter.get("health"), fighter.get("health"), flush=True)
        break
    shooter_distance = math.dist((foe["x"], foe["z"]), (shooter["x"], shooter["z"]))
    fighter_distance = math.dist((foe["x"], foe["z"]), (fighter["x"], fighter["z"]))
    if shooter_distance > BOW_RANGE:
        game("order_pawn", {"id": SHOOTER, "x": foe["x"], "z": foe["z"] - STAND_OFF, "index": 0})
        shooter_action = "approach"
    else:
        if "attacking" not in str(shooter.get("job")):
            order(SHOOTER, TARGET, "Fire at")
        shooter_action = "fire"
    if fighter_distance > 2 and shooter_distance <= BOW_RANGE + 6:
        if "attacking" not in str(fighter.get("job")):
            order(FIGHTER, TARGET, "Melee attack")
        fighter_action = "charge"
    else:
        fighter_action = "wait"
    print(step, "shooter", shooter_action, round(shooter_distance), "fighter", fighter_action, round(fighter_distance), "foe", foe.get("health"), "me", shooter.get("health"), fighter.get("health"), flush=True)
    game("wait_for_event", {"maxGameHours": 0.02, "maxSeconds": 15, "pause": "always"})
