import re
from dataclasses import dataclass


@dataclass(frozen=True)
class PromptFacts:
    hostile_count: int
    has_growing_zone: bool
    storage_full: bool
    unarmed_fighters: tuple[str, ...]
    loose_weapons: tuple[str, ...]
    refused_orders: tuple[str, ...]
    open_events: tuple[int, ...]
    hurt_colonists: tuple[str, ...]
    has_medical_bed: bool | None


HOSTILE_COUNT = re.compile(r"^Hostiles on the map: (\d+)", re.MULTILINE)
COLONIST_LINE = re.compile(r"^  (\S[^,]*), \d+\.")
WEAPON_LINE = re.compile(r"^    Weapon: (.*?)\. (.*)$")
HEALTH_LINE = re.compile(r"^    Health: (.*)$")
LOOSE_WEAPON_LINE = re.compile(r"^  (.+) at \(\d+,\d+\), ")
REFUSED_ORDER_LINE = re.compile(r"^  (.+?): Refused: ")
REPEAT_COUNT = re.compile(r" x\d+$")
EVENT_LINE = re.compile(r"^  #(\d+) ")
BEDS_LINE = re.compile(r"^Beds: (.*)$", re.MULTILINE)
SIGNS_OF_AN_UNTENDED_INJURY = ("bleeding", "bleeds to death", "needs tending")


def read_prompt_facts(prompt: str) -> PromptFacts:
    lines = prompt.splitlines()
    hostiles = HOSTILE_COUNT.search(prompt)
    zones = block(lines, "Zones:")
    problems = block(lines, "Problems:")
    colonists = block(lines, "Colonists:")
    return PromptFacts(
        hostile_count=int(hostiles.group(1)) if hostiles else 0,
        has_growing_zone=any(zone.strip().startswith("Growing zone") for zone in zones)
        and not any("no growing zone yet" in problem for problem in problems),
        storage_full=any("outside storage" in problem for problem in problems),
        unarmed_fighters=unarmed_fighters(colonists),
        loose_weapons=tuple(
            match.group(1)
            for line in block(lines, "Weapons lying on the home map:")
            if (match := LOOSE_WEAPON_LINE.match(line))
        ),
        refused_orders=tuple(
            REPEAT_COUNT.sub("", match.group(1))
            for line in block(lines, "My last orders, oldest first:")
            if (match := REFUSED_ORDER_LINE.match(line))
        ),
        open_events=tuple(
            int(match.group(1))
            for line in block(lines, "Events waiting for my answer:")
            if (match := EVENT_LINE.match(line))
        ),
        hurt_colonists=hurt_colonists(colonists),
        has_medical_bed=has_medical_bed(prompt),
    )


def block(lines: list[str], header: str) -> list[str]:
    if header not in lines:
        return []
    start = lines.index(header) + 1
    entries = []
    for line in lines[start:]:
        if not line.startswith("  "):
            break
        entries.append(line)
    return entries


def lines_by_colonist(colonist_lines: list[str]) -> list[tuple[str, str]]:
    owned = []
    name = ""
    for line in colonist_lines:
        colonist = COLONIST_LINE.match(line)
        if colonist:
            name = colonist.group(1)
        else:
            owned.append((name, line))
    return owned


def unarmed_fighters(colonist_lines: list[str]) -> tuple[str, ...]:
    return tuple(
        name
        for name, line in lines_by_colonist(colonist_lines)
        if (weapon := WEAPON_LINE.match(line))
        and weapon.group(1) == "no weapon"
        and not weapon.group(2).startswith("Cannot fight")
    )


def hurt_colonists(colonist_lines: list[str]) -> tuple[str, ...]:
    return tuple(
        name
        for name, line in lines_by_colonist(colonist_lines)
        if (health := HEALTH_LINE.match(line))
        and any(sign in health.group(1) for sign in SIGNS_OF_AN_UNTENDED_INJURY)
    )


def has_medical_bed(prompt: str) -> bool | None:
    beds = BEDS_LINE.search(prompt)
    if beds is None:
        return None
    return " medical" in f" {beds.group(1)}"
