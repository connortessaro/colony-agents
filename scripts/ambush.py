import json
import math
import subprocess
import sys

PAWN = "Human997"
CLUB = "MeleeWeapon_Club46112"
REPO = "/Users/tessaro/rimworld-agent"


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
    out = subprocess.run(
        ["uv", "run", "rw", "order", PAWN, target, text],
        capture_output=True,
        text=True,
        cwd=REPO,
    )
    return out.stdout[:80]


def hostiles():
    things = game("list_things", {"category": "pawn", "faction": "hostile", "summary": False}).get("things", [])
    return [thing for thing in things if str(thing.get("id", "")).startswith("Human")]


def finish():
    game("draft", {"action": "undraft", "ids": PAWN})
    needs = {n["label"]: n["percent"] for n in game("get_pawn", {"id": PAWN, "tab": "needs"}).get("needs", [])}
    if needs.get("Food", 100) < 20:
        rice = game("list_things", {"category": "item", "defName": "RawRice", "summary": False}).get("things", [])
        if rice:
            print(order(rice[0]["id"], "Consume"))
    else:
        print(order(PAWN, "Prioritize tending"))


def run(max_steps):
    swapped = False
    step_hours = 0.1
    for step in range(max_steps):
        game(
            "wait_for_event", {"maxGameHours": step_hours, "maxSeconds": 15, "pause": "always"}
        )
        me = game("get_pawn", {"id": PAWN})
        foes = hostiles()
        if not foes:
            if swapped:
                print("fight over, hp", me.get("health"))
                finish()
                return
            continue
        foe = min(foes, key=lambda f: math.dist((f["x"], f["z"]), (me["x"], me["z"])))
        distance = math.dist((foe["x"], foe["z"]), (me["x"], me["z"]))
        foe_hp = game("get_pawn", {"id": foe["id"]}).get("health")
        step_hours = 0.1 if distance > 70 else 0.015
        if distance > 45 and not swapped:
            continue
        if distance > 3 and not swapped:
            game("draft", {"action": "draft", "ids": PAWN})
            order(foe["id"], "Fire at")
        elif not swapped:
            print(
                "swap to club, distance",
                round(distance),
                "foe hp",
                foe_hp,
                "my hp",
                me.get("health"),
            )
            print(order(CLUB, "Equip"))
            swapped = True
        else:
            order(foe["id"], "Melee attack")
        print(
            step,
            "d",
            round(distance),
            "foe",
            foe_hp,
            "me",
            me.get("health"),
            me.get("job"),
        )
        if me.get("health", 100) <= 25:
            print("LOW HP")
            return


run(int(sys.argv[1]))
finish()
