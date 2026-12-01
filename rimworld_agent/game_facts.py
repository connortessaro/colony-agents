import math
from typing import Any

Cell = tuple[int, int]

TICKS_PER_GAME_HOUR = 2500
HOURS_PER_DAY = 24
HIDDEN_BLOOD_LOSS_SEVERITY = 0.15
PERSON_DEF = "Human"
WOOD = "WoodLog"
ADDICTION_DRUGS: dict[str, tuple[str, ...]] = {
    "go-juice": ("GoJuice",),
    "psychite": ("Yayo", "Flake", "PsychiteTea"),
    "alcohol": ("Beer",),
    "wake-up": ("WakeUp",),
    "smokeleaf": ("SmokeleafJoint",),
    "luciferium": ("Luciferium",),
}


def distance(first: Cell, second: Cell) -> float:
    return math.dist(first, second)


def cells_between(first: Cell, second: Cell) -> int:
    return round(distance(first, second))


def is_person(thing: dict[str, Any]) -> bool:
    return thing.get("def") == PERSON_DEF
