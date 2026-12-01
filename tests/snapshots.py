import json
import re
from typing import Any

from rimworld_agent.snapshot import Colonist, GameSnapshot, Problem

RW_CALL = re.compile(r"uv run rw call (\S+) '(\{.*?\})'")
RW_ORDER = re.compile(r'uv run rw order (\S+) (\S+) "([^"]+)"')

EMPTY_SNAPSHOT = GameSnapshot(
    paused=True,
    dialog_open=False,
    date="1st of Aprimay, 5500",
    hour=12,
    outdoor_temperature=10.0,
    colonists=(),
    rooms=(),
    hostiles=(),
    construction_sites=(),
    stock=(),
    nutrition_by_def={},
    forbidden_items=(),
    power_producers=(),
    alerts=(),
)


def make_colonist(
    colonist_id: str,
    mood: int = 60,
    mental_state: str | None = None,
    downed: bool = False,
) -> Colonist:
    return Colonist(
        id=colonist_id,
        name=colonist_id,
        mood=mood,
        food_percent=80,
        job="working",
        mental_state=mental_state,
        weapon=None,
        downed=downed,
        x=1,
        z=1,
    )


def kinds(problems: list[Problem]) -> list[str]:
    return [problem.kind for problem in problems]


def commands_in(fix: str) -> list[tuple[str, dict[str, Any]]]:
    return [(tool, json.loads(args)) for tool, args in RW_CALL.findall(fix)]


def orders_in(fix: str) -> list[tuple[str, str, str]]:
    return RW_ORDER.findall(fix)
