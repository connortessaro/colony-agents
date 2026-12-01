import json
import math
import time
from collections.abc import Callable
from dataclasses import dataclass
from typing import Any

from rimworld_agent.client import GameServerError, ToolCaller
from rimworld_agent.command_lines import rw_call
from rimworld_agent.pawn_facts import blood_loss_severity, hours_to_death

LONGEST_WAIT_SECONDS = 90
OLDEST_WAIT_CAP_SECONDS = 600
TICKS_PER_GAME_HOUR = 2500
SHORTEST_STEP_SECONDS = 5
HIGHEST_HIDDEN_BLOOD_LOSS = 0.15
DIALOG_KINDS = {"messageBox", "choice", "floatMenu"}

Detail = dict[str, Any]


class WaitAlreadyRunning(GameServerError):
    def __init__(self) -> None:
        super().__init__(
            "The game is still running an earlier wait, so it refused this one. "
            "This happens when a `rw wait` is stopped before it ends, for example by a command timeout: "
            "the game keeps the old wait open and refuses every new one until it ends. "
            "Nothing ran and no game time passed. There are two ways out. "
            "1) Let game time run until the old wait reaches its game-hour limit: someone unpauses the game, or you run `uv run rw call set_speed '{\"action\": \"normal\"}'` and then `uv run rw state` to pause again. "
            f"2) Wait in real time for its time limit, which ends it at most {OLDEST_WAIT_CAP_SECONDS} seconds after it started. "
            "Then run `uv run rw wait` again. Never stop a running `rw wait`."
        )


def is_stale_wait_error(text: str) -> bool:
    return "wait is already in progress" in text.lower()


def wait_game_hours(
    client: ToolCaller, hours: float, max_seconds: int = LONGEST_WAIT_SECONDS
) -> Any:
    try:
        result = client.call_tool(
            "wait_for_event",
            {"maxGameHours": hours, "maxSeconds": max_seconds, "pause": "always"},
            timeout_seconds=max_seconds + 15,
        )
    except GameServerError as error:
        if is_stale_wait_error(str(error)):
            raise WaitAlreadyRunning() from error
        raise
    return result


@dataclass(frozen=True)
class ColonistAtStart:
    id: str
    name: str
    health: int | None


Check = Callable[[ToolCaller, float | None, tuple[ColonistAtStart, ...]], Detail | None]


@dataclass(frozen=True)
class ConditionKind:
    step_hours: float
    takes_number: bool
    check: Check


@dataclass(frozen=True)
class StopCondition:
    kind: str
    limit: float | None

    @property
    def text(self) -> str:
        return self.kind if self.limit is None else f"{self.kind}:{self.limit:g}"


@dataclass(frozen=True)
class WaitOutcome:
    stopped_because: str
    game_hours: float
    detail: Detail | None
    last_reply: Any


def cells_apart(first: dict[str, Any], second: dict[str, Any]) -> int:
    return round(math.dist((first["x"], first["z"]), (second["x"], second["z"])))


def hostile_within(
    client: ToolCaller, limit: float | None, colonists: tuple[ColonistAtStart, ...]
) -> Detail | None:
    colonist_ids = {colonist.id for colonist in colonists}
    things = (
        client.call_tool("list_things", {"category": "pawn", "limit": 1000}).get(
            "things"
        )
        or []
    )
    on_map_colonists = [thing for thing in things if thing["id"] in colonist_ids]
    standing_hostiles = [
        thing
        for thing in things
        if thing.get("hostile") and not thing.get("downed") and not thing.get("dead")
    ]
    pairs = [
        (cells_apart(hostile, colonist), hostile, colonist)
        for hostile in standing_hostiles
        for colonist in on_map_colonists
    ]
    if not pairs:
        return None
    cells, hostile, colonist = min(pairs, key=lambda pair: pair[0])
    if limit is None or cells > limit:
        return None
    return {"hostileId": hostile["id"], "colonistId": colonist["id"], "cells": cells}


def colonist_hurt(
    client: ToolCaller, limit: float | None, colonists: tuple[ColonistAtStart, ...]
) -> Detail | None:
    health_now = {
        colonist["id"]: colonist.get("health")
        for colonist in client.call_tool("list_colonists", {}).get("colonists") or []
    }
    for colonist in colonists:
        now = health_now.get(colonist.id)
        if colonist.health is not None and now is not None and now < colonist.health:
            return {
                "colonistId": colonist.id,
                "healthBefore": colonist.health,
                "healthNow": now,
            }
    return None


def bleeding_under(
    client: ToolCaller, limit: float | None, colonists: tuple[ColonistAtStart, ...]
) -> Detail | None:
    for colonist in colonists:
        health = client.call_tool("get_pawn", {"id": colonist.id, "tab": "health"})
        bleed_rate = health.get("bleedRatePerDay") or 0.0
        severity = blood_loss_severity(health)
        hours = hours_to_death(
            bleed_rate, HIGHEST_HIDDEN_BLOOD_LOSS if severity is None else severity
        )
        if hours is not None and limit is not None and hours < limit:
            return {
                "colonistId": colonist.id,
                "hoursToDeath": round(hours, 1),
                "bleedRatePerDay": bleed_rate,
                "bloodLossSeverity": severity,
            }
    return None


CONDITION_KINDS: dict[str, ConditionKind] = {
    "hostile-within": ConditionKind(
        step_hours=0.02, takes_number=True, check=hostile_within
    ),
    "hurt": ConditionKind(step_hours=0.05, takes_number=False, check=colonist_hurt),
    "bleeding-under": ConditionKind(
        step_hours=0.1, takes_number=True, check=bleeding_under
    ),
}
CONDITION_EXAMPLES = "hostile-within:15, hurt, or bleeding-under:10"


def parse_stop_condition(text: str) -> StopCondition:
    kind, _, number = text.partition(":")
    if kind not in CONDITION_KINDS:
        raise ValueError(f"unknown condition {text!r}. Use {CONDITION_EXAMPLES}.")
    if not CONDITION_KINDS[kind].takes_number:
        if number:
            raise ValueError(f"{kind} takes no number. Use {CONDITION_EXAMPLES}.")
        return StopCondition(kind=kind, limit=None)
    try:
        return StopCondition(kind=kind, limit=float(number))
    except ValueError:
        raise ValueError(f"{kind} needs a number, such as {kind}:10.") from None


def read_colonists_at_start(client: ToolCaller) -> tuple[ColonistAtStart, ...]:
    return tuple(
        ColonistAtStart(
            id=colonist["id"], name=colonist["name"], health=colonist.get("health")
        )
        for colonist in client.call_tool("list_colonists", {}).get("colonists") or []
    )


def make_outcome(
    stopped_because: str, ticks_waited: int, detail: Detail | None, last_reply: Any
) -> WaitOutcome:
    return WaitOutcome(
        stopped_because=stopped_because,
        game_hours=round(ticks_waited / TICKS_PER_GAME_HOUR, 4),
        detail=detail,
        last_reply=last_reply,
    )


def wait_until(
    client: ToolCaller,
    hours: float,
    condition: StopCondition,
    clock: Callable[[], float] = time.monotonic,
) -> WaitOutcome:
    started = clock()
    kind = CONDITION_KINDS[condition.kind]
    colonists = read_colonists_at_start(client)
    ticks_to_wait = round(hours * TICKS_PER_GAME_HOUR)
    ticks_waited = 0
    last_reply: dict[str, Any] | None = None

    while True:
        detail = kind.check(client, condition.limit, colonists)
        if detail is not None:
            return make_outcome(condition.text, ticks_waited, detail, last_reply)
        if last_reply is not None and last_reply.get("cause") != "timeout":
            cause = last_reply.get("cause") or "unknown"
            return make_outcome(cause, ticks_waited, None, last_reply)
        if ticks_waited >= ticks_to_wait:
            return make_outcome("timeout", ticks_waited, None, last_reply)
        seconds_left = LONGEST_WAIT_SECONDS - (clock() - started)
        if seconds_left < SHORTEST_STEP_SECONDS:
            return make_outcome("realTimeLimit", ticks_waited, None, last_reply)
        step_ticks = min(
            round(kind.step_hours * TICKS_PER_GAME_HOUR), ticks_to_wait - ticks_waited
        )
        step_reply: dict[str, Any] = wait_game_hours(
            client, step_ticks / TICKS_PER_GAME_HOUR, max_seconds=int(seconds_left)
        )
        ticks_waited += step_reply.get("ticksWaited") or 0
        last_reply = step_reply


def outcome_json(outcome: WaitOutcome) -> dict[str, Any]:
    return {
        "stoppedBecause": outcome.stopped_because,
        "gameHours": outcome.game_hours,
        "detail": outcome.detail,
        "lastWait": outcome.last_reply,
    }


@dataclass(frozen=True)
class Dialog:
    index: int
    window_type: str
    title: str | None
    text: str | None
    choices: tuple[str, ...]
    fix: str


def stopped_by_dialog(reply: Any) -> bool:
    return (
        isinstance(reply, dict)
        and reply.get("cause") == "forcePaused"
        and not reply.get("ticksWaited")
    )


def describe_choice(option: dict[str, Any], fallback_index: int) -> str:
    index = option.get("index", fallback_index)
    label = option.get("label") or option.get("key") or ""
    if option.get("disabled"):
        return f"{index} {label} (disabled: {option.get('disabledReason') or 'no reason given'})"
    return f"{index} {label}"


def dialog_fix_args(window: dict[str, Any]) -> dict[str, Any]:
    if window.get("kind") == "messageBox":
        buttons = window.get("buttons") or []
        return {"button": buttons[0]["key"]} if buttons else {"close": True}
    options = window.get("options") or []
    enabled = [
        option.get("index", position)
        for position, option in enumerate(options)
        if not option.get("disabled")
    ]
    return {"option": str(enabled[0])} if enabled else {"close": True}


def read_pausing_dialog(client: ToolCaller) -> Dialog | None:
    windows = client.call_tool("list_windows", {}).get("windows") or []
    dialogs = [
        window
        for window in windows
        if window.get("kind") in DIALOG_KINDS or window.get("forcePause")
    ]
    if not dialogs:
        return None
    top = dialogs[-1]
    choices = top.get("options") or top.get("buttons") or []
    return Dialog(
        index=top["index"],
        window_type=top.get("type") or "",
        title=top.get("title"),
        text=top.get("text"),
        choices=tuple(
            describe_choice(choice, position) for position, choice in enumerate(choices)
        ),
        fix=rw_call("window_action", dialog_fix_args(top)),
    )


def format_dialog(dialog: Dialog | None) -> str:
    if dialog is None:
        return "The game paused itself after 0 ticks, but list_windows shows no dialog. Take a screenshot: uv run rw call screenshot '{}'"
    lines = [
        f"The wait ended after 0 ticks because a {dialog.window_type} dialog paused the game. Answer it before you wait again.",
        f"  title: {dialog.title or 'none'}",
    ]
    if dialog.text:
        lines.append(f"  text: {json.dumps(dialog.text)}")
    lines.extend(f"  choice {choice}" for choice in dialog.choices)
    lines.append(f"  fix: {dialog.fix}")
    return "\n".join(lines)
