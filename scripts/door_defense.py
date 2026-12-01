import json
import math
import subprocess
import sys

PAWN = "Human997"
REPO = "/Users/tessaro/rimworld-agent"
DOOR = (121, 109)
SAFE_SPOT = (120, 112)


def game(tool, args):
    result = subprocess.run(
        ["uv", "run", "rw", "call", tool, json.dumps(args)],
        capture_output=True,
        text=True,
        cwd=REPO,
    )
    if result.returncode != 0:
        raise SystemExit(f"`{tool}` failed: {result.stderr.strip()}")
    return json.loads(result.stdout)


def order(target, text):
    subprocess.run(
        ["uv", "run", "rw", "order", PAWN, target, text],
        capture_output=True,
        text=True,
        cwd=REPO,
    )


def raiders():
    things = game(
        "list_things", {"category": "pawn", "faction": "hostile", "summary": False}
    ).get("things", [])
    return [thing for thing in things if thing["id"].startswith("Human")]


game("draft", {"action": "draft", "ids": PAWN})
game("order_pawn", {"id": PAWN, "x": DOOR[0], "z": DOOR[1], "index": 0})
retreating = False
for step in range(int(sys.argv[1])):
    foes = raiders()
    me = game("get_pawn", {"id": PAWN})
    if not foes:
        print("no raiders left, hp", me.get("health"), flush=True)
        break
    foe = min(foes, key=lambda f: math.dist((f["x"], f["z"]), (me["x"], me["z"])))
    distance = math.dist((foe["x"], foe["z"]), (me["x"], me["z"]))
    foe_hp = game("get_pawn", {"id": foe["id"]}).get("health")
    if retreating and distance > 18:
        retreating = False
        game("order_pawn", {"id": PAWN, "x": DOOR[0], "z": DOOR[1], "index": 0})
        action = "back to the door"
    elif distance <= 7 and not retreating:
        retreating = True
        game("order_pawn", {"id": PAWN, "x": SAFE_SPOT[0], "z": SAFE_SPOT[1], "index": 0})
        action = "retreat inside"
    elif 7 < distance <= 28 and not retreating:
        if "attacking" not in str(me.get("job")):
            order(foe["id"], "Fire at")
        action = "fire"
    else:
        action = "hold"
    print(step, "d", round(distance), "me", me.get("health"), "foe", foe_hp, action, "|", foe.get("x"), foe.get("z"), flush=True)
    if me.get("health", 100) <= 30 or "downed" in str(me.get("job")):
        print("SMITH DOWN", flush=True)
        break
    pace = 0.1 if distance > 45 else 0.02
    game("wait_for_event", {"maxGameHours": pace, "maxSeconds": 15, "pause": "always"})
