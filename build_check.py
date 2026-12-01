#!/usr/bin/env python3
import json, subprocess

def call(tool, args):
    r = subprocess.run(["python3", "/Users/tessaro/rimworld-agent/rw.py", tool, json.dumps(args)],
                       capture_output=True, text=True)
    try:
        return json.loads(r.stdout)
    except Exception:
        return {"_raw": r.stdout[:200]}

bp = call("list_things", {"category": "blueprint", "summary": False})
for t in bp.get("things", []):
    ins = call("inspect_thing", {"id": t["id"]})
    s = ins.get("inspectString", "")
    work = [l for l in s.split("\n") if "Work left" in l]
    contained = [l for l in s.split("\n") if "Contained" in l or "/" in l and "Steel" in l or "Wood" in l]
    print(t["id"], t["def"], (t.get("x"), t.get("z")))
    for line in work + contained:
        print("   ", line.strip())
pg = call("list_power_grids", {})
for n in pg.get("nets", []):
    print(f"power: gain={n['gainWatts']} active={n['hasActivePowerSource']}")
rooms = [("barracks", 128, 132)]
for name, x, z in rooms:
    r = call("get_room", {"x": x, "z": z})
    print(f"room {name}: {round(r.get('temperature',0),1)}C enclosed={r.get('properRoom')}")
