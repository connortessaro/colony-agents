#!/usr/bin/env python3
import json, subprocess, sys

def call(tool, args):
    r = subprocess.run(["python3", "/Users/tessaro/rimworld-agent/rw.py", tool, json.dumps(args)],
                       capture_output=True, text=True)
    try:
        return json.loads(r.stdout)
    except Exception:
        return {"_raw": r.stdout[:200]}

alerts = []
st = call("get_status", {})
al = call("get_alerts", {})
for a in al.get("activeAlerts", []):
    if a["priority"] in ("High", "Critical"):
        alerts.append(f"HIGH {a['label']}")

res = call("get_resource_readout", {})
flat = {}
for cat in res.get("categories", []):
    for it in cat.get("items", []):
        flat[it["label"]] = it["count"]
meals = flat.get("simple meal", 0) + flat.get("packaged survival meal", 0) + flat.get("pemmican", 0)
cols = call("list_colonists", {})
n = max(cols.get("colonistCount", 3), 1)
if meals < n * 2:
    alerts.append(f"FOOD CRISIS: {meals} meals for {n} colonists")

for c in cols.get("colonists", []):
    p = call("get_pawn", {"name": c["name"].split()[0], "tab": "needs"})
    needs = {x["label"]: x["percent"] for x in p.get("needs", [])}
    h = call("get_pawn", {"name": c["name"].split()[0], "tab": "health"})
    bad = [x["label"] for x in h.get("hediffs", [])
           if any(k in x["label"] for k in ("Hypothermia", "Frostbite", "Malnutrition", "plague", "flu"))]
    if c["mood"] <= 15:
        alerts.append(f"{c['name'].split()[0]}: mood {c['mood']} — break imminent")
    if needs.get("Food", 100) < 15:
        alerts.append(f"{c['name'].split()[0]}: starving ({needs.get('Food')}%)")
    for b in bad:
        alerts.append(f"{c['name'].split()[0]}: {b}")

bp = call("list_things", {"category": "blueprint", "summary": True})
for g in bp.get("groups", []):
    alerts.append(f"unbuilt blueprint: {g['label']} x{g['count']}")

hos = call("list_things", {"category": "pawn", "faction": "hostile", "summary": True})
if hos.get("groups"):
    alerts.append("HOSTILES: " + ", ".join(f"{g['label']} x{g['count']}" for g in hos["groups"]))

print("PAUSED" if st.get("paused") else "RUNNING", st.get("time", {}).get("date", "?"))
if alerts:
    print("CRISIS LIST:")
    for a in alerts:
        print("  !", a)
else:
    print("no crises")
