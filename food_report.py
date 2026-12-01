#!/usr/bin/env python3
import json, subprocess

def call(tool, args):
    r = subprocess.run(["python3", "/Users/tessaro/rimworld-agent/rw.py", tool, json.dumps(args)],
                       capture_output=True, text=True)
    try:
        return json.loads(r.stdout)
    except Exception:
        return {"_raw": r.stdout[:200]}

report = {}
res = call("get_resource_readout", {})
flat = {}
for cat in res.get("categories", []):
    for it in cat.get("items", []):
        flat[it["label"]] = it["count"]

meals = (flat.get("simple meal", 0) * 0.9 + flat.get("packaged survival meal", 0) * 0.9
         + flat.get("pemmican", 0) * 0.5)
raw = (flat.get("meat", 0) + sum(v for k, v in flat.items() if k.endswith("meat")))
report["meals_nutrition"] = round(meals, 1)
report["raw_nutrition"] = raw
cols = call("list_colonists", {})
n = cols.get("colonistCount", 3)
report["runway_days_meals"] = round(meals / (n * 1.6), 1)

items = call("list_things", {"category": "item", "summary": False, "confirm": True, "limit": 900})
corpses = []
for t in items.get("things", []):
    if "(dead)" in t.get("label", "").lower():
        acts = [a.get("label") for a in t.get("actions", [])]
        corpses.append({"id": t["id"], "label": t["label"], "pos": (t.get("x"), t.get("z")),
                        "forbidden": "Allow" in acts})
report["corpses"] = corpses

for defname in ("FueledStove", "TableButcher", "FueledSmithy", "WoodFiredGenerator"):
    b = call("list_things", {"category": "building", "defName": defname, "summary": False})
    for t in b.get("things", []):
        ins = call("inspect_thing", {"id": t["id"]}).get("inspectString", "")
        fuel = [line for line in ins.split("\n") if "Fuel" in line or "fuel" in line]
        if fuel:
            report[defname + " " + t["id"]] = fuel[0].strip()

bills = []
stove = call("list_things", {"category": "building", "defName": "FueledStove", "summary": False})
for t in stove.get("things", []):
    bl = call("list_bills", {"id": t["id"]})
    for x in bl.get("bills", []):
        bills.append(f"stove: {x['label']} {x['repeatMode']} {x.get('info','')} suspended={x['suspended']}")
table = call("list_things", {"category": "building", "defName": "TableButcher", "summary": False})
for t in table.get("things", []):
    bl = call("list_bills", {"id": t["id"]})
    for x in bl.get("bills", []):
        bills.append(f"butcher: {x['label']} {x['repeatMode']} suspended={x['suspended']}")
report["bills"] = bills

print(json.dumps(report, indent=1))
