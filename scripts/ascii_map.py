import json
import subprocess
import sys

REPO = "/Users/tessaro/rimworld-agent"
SYMBOLS = {
    "Wall": "#",
    "Door": "D",
    "Bed": "b",
    "TrapSpike": "^",
    "Campfire": "f",
    "SleepingSpot": "s",
}


def game(tool, args):
    result = subprocess.run(
        ["uv", "run", "rw", "call", tool, json.dumps(args)],
        capture_output=True,
        text=True,
        cwd=REPO,
    )
    return json.loads(result.stdout)


center_x, center_z, radius = int(sys.argv[1]), int(sys.argv[2]), int(sys.argv[3])
grid = {}
for category in ("building", "pawn"):
    things = game(
        "list_things",
        {
            "category": category,
            "summary": False,
            "nearX": center_x,
            "nearZ": center_z,
            "radius": radius + 4,
            "limit": 1000,
        },
    ).get("things", [])
    for thing in things:
        if category == "pawn":
            symbol = "S" if thing["id"] == "Human997" else "W"
        else:
            symbol = SYMBOLS.get(thing["def"], "o")
        grid[(thing["x"], thing["z"])] = symbol

print("x from", center_x - radius, "to", center_x + radius, "| z grows downward in this print as it grows upward in game (north is up)")
for z in range(center_z + radius, center_z - radius - 1, -1):
    row = "".join(grid.get((x, z), ".") for x in range(center_x - radius, center_x + radius + 1))
    print(f"{z:4} {row}")
