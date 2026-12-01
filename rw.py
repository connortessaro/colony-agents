#!/usr/bin/env python3
import json, sys, urllib.request

URL = "http://localhost:8787/mcp"


def call(name, args=None):
    body = json.dumps({"jsonrpc": "2.0", "id": 1, "method": "tools/call",
                       "params": {"name": name, "arguments": args or {}}}).encode()
    req = urllib.request.Request(URL, body, {"Content-Type": "application/json",
                                             "Accept": "application/json, text/event-stream"})
    try:
        raw = urllib.request.urlopen(req, timeout=90).read().decode()
    except Exception as e:
        return {"_rpc_error": {"code": -1, "message": f"server unreachable: {e}"}}
    if raw.startswith("{"):
        d = json.loads(raw)
    else:
        lines = [l[6:] for l in raw.splitlines() if l.startswith("data: ")]
        d = json.loads(lines[-1]) if lines else {"err": raw[:300]}
    r = d.get("result")
    if not r:
        return {"_rpc_error": d.get("error")}
    text = r["content"][0]["text"]
    try:
        return json.loads(text)
    except json.JSONDecodeError:
        return text


def main():
    if len(sys.argv) == 1:
        print("usage: rw.py tool [json-args] | rw.py batch '<json-list-of-[tool,args]>'")
        return
    if sys.argv[1] == "batch":
        ops = json.loads(sys.argv[2])
        for tool, args in ops:
            out = call(tool, args)
            ok = out.get("ok") if isinstance(out, dict) else "text"
            print(f"== {tool} ok={ok}\n{json.dumps(out)[:400]}")
        return
    out = call(sys.argv[1], json.loads(sys.argv[2]) if len(sys.argv) > 2 else {})
    sys.stdout.write(json.dumps(out) if not isinstance(out, str) else out)


if __name__ == "__main__":
    main()
