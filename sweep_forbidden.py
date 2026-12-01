#!/usr/bin/env python3
import json, subprocess

def call(tool, args):
    r = subprocess.run(["python3", "/Users/tessaro/rimworld-agent/rw.py", tool, json.dumps(args)],
                       capture_output=True, text=True)
    try:
        return json.loads(r.stdout)
    except Exception:
        return {"_raw": r.stdout[:200]}

def sweep():
    items = call("list_things", {"category": "item", "summary": False, "confirm": True, "limit": 900})
    out = []
    for t in items.get("things", []):
        acts = [a.get("label") for a in t.get("actions", [])]
        if "Allow" in acts:
            r = call("do_thing_action", {"id": t["id"], "label": "Allow"})
            out.append((t["label"], t["id"], r.get("ok")))
    return out

if __name__ == "__main__":
    fixed = sweep()
    print(f"unforbidden {len(fixed)} items:")
    for label, tid, ok in fixed:
        print(f"  {ok}  {label} ({tid})")
