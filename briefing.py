#!/usr/bin/env python3
import json, subprocess

def call(tool, args):
    r = subprocess.run(["python3", "/Users/tessaro/rimworld-agent/rw.py", tool, json.dumps(args)],
                       capture_output=True, text=True)
    try:
        return json.loads(r.stdout)
    except Exception:
        return {"_raw": r.stdout[:200]}

out = []
say = out.append

st = call("get_status", {})
say(f"TIME {st.get('time',{}).get('date','?')} | paused={st.get('paused')} speed={st.get('timeSpeed')}")
say(f"danger: {json.dumps(st.get('bundled',{}).get('get_alerts',{}).get('dangerByMap','?'))}")

al = call("get_alerts", {})
say("alerts: " + "; ".join(f"{a['priority'][:1]}:{a['label']}" for a in al.get("activeAlerts", [])))
msgs = al.get("recentMessages", [])
if msgs:
    say("recent: " + " | ".join(m.get("text", "")[:60] for m in msgs[:4]))

res = call("get_resource_readout", {})
flat = []
for cat in res.get("categories", []):
    for it in cat.get("items", []):
        flat.append(f"{it['label']} {it['count']}")
say("stock: " + ", ".join(flat) if flat else "stock: EMPTY")
say(f"total items on map: {res.get('totalItems')}")

cols = call("list_colonists", {})
for c in cols.get("colonists", []):
    p = call("get_pawn", {"name": c["name"].split()[0], "tab": "needs"})  # needs+health could merge
    needs = {n["label"]: n["percent"] for n in p.get("needs", [])}
    h = call("get_pawn", {"name": c["name"].split()[0], "tab": "health"})
    bad = [f"{x['label']}({x.get('severity','?')})" for x in h.get("hediffs", [])]
    say(f"{c['name'].split()[0]:8} mood={c['mood']:3} food={needs.get('Food','?'):3} sleep={needs.get('Sleep','?'):3} "
        f"temp_room? job={c['job'][:28]:28} hediffs={','.join(bad) if bad else '-'}")

for nm in ("Kimiko", "Ludmilla", "Gin"):
    g = call("get_pawn", {"name": nm, "tab": "gear"})
    eq = [x["label"][:20] for x in g.get("equipment", [])]
    ap = [x["label"][:20] for x in g.get("apparel", [])]
    say(f"{nm:8} weapon={eq or '-'}")

rc = call("get_room", {"x": 128, "z": 132})
say(f"barracks: {round(rc.get('temperature',0),1)}C enclosed={rc.get('properRoom')} cells={rc.get('cellCount')}")

pg = call("list_power_grids", {})
for n in pg.get("nets", []):
    say(f"power: gain={n['gainWatts']}W active={n['hasActivePowerSource']}")

rr = call("get_research", {})
cur = rr.get("current")
say("research: " + (f"{cur['label']} {cur['progressPercent']}%" if cur else "none"))

bp = call("list_things", {"category": "blueprint", "summary": True})
if bp.get("groups"):
    say("blueprints: " + ", ".join(f"{g['label']} x{g['count']}" for g in bp["groups"]))

wild = call("list_wildlife", {})
say("wildlife: " + (", ".join(f"{a['kind']}({a['id']})" for a in wild.get("animals", [])) or "NONE"))

hos = call("list_things", {"category": "pawn", "faction": "hostile", "summary": True})
hs = hos.get("groups", [])
say("hostiles: " + (", ".join(f"{g['label']} x{g['count']}" for g in hs) or "none"))

print("\n".join(out))
