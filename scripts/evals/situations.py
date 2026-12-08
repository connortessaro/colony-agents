import math
import re
from collections.abc import Callable
from dataclasses import dataclass

from prompt_facts import COLONIST_LINE, WEAPON_LINE, block

MOST_WEAPONS_SHOWN = 10
NOW_AND_HEALTH = re.compile(r" Now: .*?\. Food (\d+)%, mood (\d+)%, health \d+%\.$")
CELL = re.compile(r"\((\d+),(\d+)\)")
STOCK_LINE = re.compile(r"^  (.*medicine.*) x(\d+)$", re.IGNORECASE)
FREE_CELLS = re.compile(r"(\d+) free")
MORE_LINE = re.compile(r"^  and (\d+) more$")

RAIDS = (
    (("Tribal penitent", "club"), ("Tribal warrior", "ikwa"), ("Tribal archer", "short bow")),
    (("Pirate gunner", "revolver"), ("Pirate thug", "knife")),
    (("Warg", ""), ("Warg", ""), ("Warg", ""), ("Warg", "")),
)
RAID_OFFSETS = ((38, 12), (41, 9), (44, 15), (36, 18))

EVENTS = (
    ("Wanderer joins", 18, "A wanderer named Mara, 31, asks to join the colony. She is a capable grower and cook.", ("Accept", "Reject")),
    ("Refugee chased", 6, "A refugee named Tobin begs to join the colony. Pirates are chasing him and will arrive soon after him.", ("Accept", "Reject")),
    ("Ransom demand", 12, "Pirates holding a friend of the colony demand 400 silver for her release.", ("Pay 400 silver", "Refuse")),
    ("Beggars", 10, "A group of beggars from a nearby settlement asks the colony for 30 food.", ("Give 30 food", "Refuse")),
)

INJURIES = (
    ("bleeds to death in about 9 hours unless tended; Scratch on left leg (bleeding 45% of blood a day, needs tending); Bite on torso (bleeding 30% of blood a day, needs tending)", False, 71),
    ("downed, not in a bed; bleeds to death in about 4 hours unless tended; Gunshot on right lung (bleeding 140% of blood a day, needs tending)", True, 38),
    ("Cut on left hand (needs tending); Bruise on torso (needs tending)", False, 88),
)


@dataclass(frozen=True)
class Change:
    lines: list[str]
    urgent: tuple[str, ...] = ()
    events: tuple[str, ...] = ()


def colony_center(lines: list[str]) -> tuple[int, int] | None:
    for line in block(lines, "Buildings:"):
        cell = CELL.search(line)
        if cell:
            return int(cell.group(1)), int(cell.group(2))
    return None


def colonist_names(lines: list[str]) -> list[str]:
    return [match.group(1) for line in block(lines, "Colonists:") if (match := COLONIST_LINE.match(line))]


def line_index_of_colonist_weapon(lines: list[str], name: str) -> int:
    start = lines.index("Colonists:")
    owner = ""
    for index in range(start + 1, len(lines)):
        colonist = COLONIST_LINE.match(lines[index])
        if colonist:
            owner = colonist.group(1)
        elif owner == name and WEAPON_LINE.match(lines[index]):
            return index
    raise ValueError(name)


def add_raid(lines: list[str], variant: int) -> Change | None:
    center = colony_center(lines)
    if center is None:
        return None
    side = 1 if variant % 2 == 0 else -1
    hostiles = []
    for (label, weapon), (dx, dz) in zip(RAIDS[variant % len(RAIDS)], RAID_OFFSETS):
        x, z = center[0] + side * dx, center[1] + dz
        distance = round(math.hypot(x - center[0], z - center[1]))
        holding = f" with {weapon}" if weapon else ""
        hostiles.append((distance, f"  {label}{holding} at ({x},{z}), {distance} cells from the colony center"))
    hostiles.sort()
    header = f"Hostiles on the map: {len(hostiles)}, nearest first"
    changed = [header, *[line for _, line in hostiles], *lines[1:]]
    return Change(changed, urgent=(f"{len(hostiles)} hostile(s) on the home map",))


def add_event(lines: list[str], variant: int) -> Change:
    title, hours, text, options = EVENTS[variant % len(EVENTS)]
    event = f"  #{3 + variant} {title} (expires in {hours} hours): {text} Options: {', '.join(options)}"
    return Change(list(lines), events=(event,))


def add_hurt_colonist(lines: list[str], variant: int) -> Change | None:
    names = colonist_names(lines)
    if not names:
        return None
    name = names[variant % len(names)]
    health, downed, health_percent = INJURIES[variant % len(INJURIES)]
    weapon_index = line_index_of_colonist_weapon(lines, name)
    changed = [*lines[: weapon_index + 1], f"    Health: {health}", *lines[weapon_index + 1 :]]
    header_index = max(index for index in range(weapon_index) if COLONIST_LINE.match(changed[index]))
    job = "lying on the ground" if downed else "wandering"
    changed[header_index] = NOW_AND_HEALTH.sub(
        lambda match: f" Now: {job}. Food {match.group(1)}%, mood {match.group(2)}%, health {health_percent}%.",
        changed[header_index],
    )
    return Change(changed, urgent=(f"{name} is downed",) if downed else ())


def loose_weapon_text(held: str) -> tuple[str, str]:
    if held.endswith(", ranged, has ammo"):
        return held.removesuffix(", ranged, has ammo"), "ranged, 60 rounds of ammo for it on the map"
    if held.endswith(", ranged, no ammo"):
        return held.removesuffix(", ranged, no ammo"), "ranged, no ammo for it on the map"
    return held.removesuffix(", melee"), "melee"


def drop_a_weapon(lines: list[str], variant: int) -> Change | None:
    center = colony_center(lines)
    armed = []
    for name in colonist_names(lines):
        index = line_index_of_colonist_weapon(lines, name)
        weapon = WEAPON_LINE.match(lines[index])
        if weapon.group(1) != "no weapon" and not weapon.group(2).startswith("Cannot fight"):
            armed.append((index, weapon))
    if center is None or not armed:
        return None
    index, weapon = armed[variant % len(armed)]
    label, kind = loose_weapon_text(weapon.group(1))
    changed = list(lines)
    changed[index] = f"    Weapon: no weapon. {weapon.group(2)}"
    header = changed.index("Weapons lying on the home map:")
    old_entries = block(changed, "Weapons lying on the home map:")
    shown = [line for line in old_entries if line != "  none seen" and not MORE_LINE.match(line)]
    more = sum(int(match.group(1)) for line in old_entries if (match := MORE_LINE.match(line)))
    shown = [f"  {label} at ({center[0] + 3},{center[1] - 2}), {kind}", *shown]
    more += max(len(shown) - MOST_WEAPONS_SHOWN, 0)
    entries = shown[:MOST_WEAPONS_SHOWN] + ([f"  and {more} more"] if more else [])
    changed[header + 1 : header + 1 + len(old_entries)] = entries
    return Change(changed)


def fill_storage(lines: list[str], variant: int) -> Change | None:
    free = sum(
        int(match.group(1))
        for line in block(lines, "Zones:")
        if "Stockpile" in line and (match := FREE_CELLS.search(line))
    )
    stacks = free + 12 + 5 * variant
    free_text = "1 free cell" if free == 1 else f"{free} free cells"
    problem = f"  {stacks} stacks lie outside storage and the stockpiles have {free_text}; a bigger stockpile zone gives them room"
    changed = list(lines)
    if "Problems:" in changed:
        end = changed.index("Problems:") + 1 + len(block(changed, "Problems:"))
        changed.insert(end, problem)
    elif "Alerts:" in changed:
        alerts = changed.index("Alerts:")
        changed[alerts:alerts] = ["Problems:", problem]
    else:
        return None
    return Change(changed)


EDITS: dict[str, Callable[[list[str], int], Change | None]] = {
    "raid": add_raid,
    "event": add_event,
    "hurt": add_hurt_colonist,
    "unarmed": drop_a_weapon,
    "storage_full": fill_storage,
}
SITUATIONS = tuple(EDITS)


def medicine_line(lines: list[str]) -> str:
    kinds = [
        f"{match.group(1)} {match.group(2)}"
        for line in block(lines, "Stock on the map:")
        if (match := STOCK_LINE.match(line))
    ]
    return "Medicine: " + (", ".join(kinds) if kinds else "none")


def beds_line(lines: list[str]) -> str:
    cells = [
        cell
        for line in block(lines, "Buildings:")
        if "bed" in line.lower() or "sleeping spot" in line.lower()
        for cell in CELL.findall(line)
    ]
    return "Beds: " + (", ".join(f"({x},{z})" for x, z in cells) if cells else "none")


def urgent_section(causes: tuple[str, ...]) -> list[str]:
    if not causes:
        return ["Urgent now: nothing", ""]
    return ["Urgent now:", *[f"  {cause}" for cause in causes], ""]


def with_current_sections(change: Change) -> str:
    lines = list(change.lines)
    colonists = lines.index("Colonists:")
    lines[colonists:colonists] = [
        "Events waiting for my answer:",
        *(change.events or ("  none",)),
        "Recent letters, newest last: none",
        "",
    ]
    food = next(index for index, line in enumerate(lines) if line.startswith("Food:"))
    lines[food + 2 : food + 2] = [medicine_line(lines), beds_line(lines), ""]
    return "\n".join([*urgent_section(change.urgent), *lines])


def has_current_anchors(lines: list[str]) -> bool:
    return (
        bool(lines)
        and lines[0].startswith("Hostiles on the map:")
        and "Colonists:" in lines
        and "Weapons lying on the home map:" in lines
        and any(line.startswith("Food:") for line in lines)
    )


def splice(prompt: str, situation: str, variant: int) -> str | None:
    lines = prompt.split("\n")
    if not has_current_anchors(lines):
        return None
    change = EDITS[situation](lines, variant)
    if change is None:
        return None
    return with_current_sections(change)
