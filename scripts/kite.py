import json
import math
import subprocess
import sys

PAWN = "Human997"
RAIDER = sys.argv[1]
RUN_TARGET = (int(sys.argv[2]), int(sys.argv[3]))
REPO = "/Users/tessaro/rimworld-agent"
SAFE_GAP = 11
SHOOT_GAP = 16
BOW_RANGE = 23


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


def order(target, text):
    subprocess.run(
        ["uv", "run", "rw", "order", PAWN, target, text],
        capture_output=True,
        text=True,
        cwd=REPO,
    )


game("draft", {"action": "draft", "ids": PAWN})
mode = "run"
last_mode = ""
for step in range(int(sys.argv[4])):
    me = game("get_pawn", {"id": PAWN})
    foe = game("get_pawn", {"id": RAIDER})
    if not foe or foe.get("dead") or foe.get("downed"):
        print("raider out", foe.get("job"), "my hp", me.get("health"), flush=True)
        break
    distance = math.dist((foe["x"], foe["z"]), (me["x"], me["z"]))
    if me.get("health", 100) <= 35 or me.get("downed"):
        print("SMITH LOW", me.get("health"), flush=True)
        break
    if distance > BOW_RANGE:
        mode = "approach"
    elif mode in ("run", "approach") and distance >= SHOOT_GAP:
        mode = "shoot"
    elif mode == "shoot" and distance <= SAFE_GAP:
        mode = "run"
    already_moving = me.get("job") == "moving."
    already_shooting = "attacking" in str(me.get("job"))
    if mode == "run":
        if not already_moving or last_mode != "run":
            game("order_pawn", {"id": PAWN, "x": RUN_TARGET[0], "z": RUN_TARGET[1], "index": 0})
    elif mode == "approach":
        if not already_moving or last_mode != "approach":
            game("order_pawn", {"id": PAWN, "x": foe["x"] - 20, "z": foe["z"], "index": 0})
    elif not already_shooting:
        order(RAIDER, "Fire at")
    last_mode = mode
    print(step, mode, "d", round(distance), "me", me.get("health"), "foe", foe.get("health"), flush=True)
    game("wait_for_event", {"maxGameHours": 0.02, "maxSeconds": 15, "pause": "always"})
