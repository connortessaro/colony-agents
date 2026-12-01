from dataclasses import dataclass
from typing import Any

from rimworld_agent.client import ToolCaller

COMBAT = "combat"
DEFAULT_LINE_COUNT = 10


@dataclass(frozen=True)
class LogLine:
    tick: int
    kind: str
    text: str
    battle: str | None


@dataclass(frozen=True)
class PawnLog:
    id: str
    name: str
    dead: bool
    lines: tuple[LogLine, ...]
    entries_read: int


def log_call(pawn_id: str) -> tuple[str, dict[str, Any]]:
    return "get_pawn", {"id": pawn_id, "tab": "log"}


def read_log_lines(log_reply: dict[str, Any]) -> tuple[LogLine, ...]:
    lines = [
        LogLine(
            tick=entry["tick"],
            kind=entry.get("type") or "",
            text=entry.get("text") or "",
            battle=entry.get("battle"),
        )
        for entry in log_reply.get("entries") or []
    ]
    return tuple(sorted(lines, key=lambda line: line.tick, reverse=True))


def newest_combat_lines(lines: tuple[LogLine, ...], count: int) -> tuple[LogLine, ...]:
    return tuple(line for line in lines if line.kind == COMBAT)[:count]


def read_pawn_log(client: ToolCaller, pawn_id: str, count: int) -> PawnLog:
    summary = client.call_tool("get_pawn", {"id": pawn_id})
    tool, args = log_call(pawn_id)
    log_reply = client.call_tool(tool, args)
    all_lines = read_log_lines(log_reply)
    return PawnLog(
        id=pawn_id,
        name=summary.get("name") or log_reply.get("name") or pawn_id,
        dead=bool(summary.get("dead")),
        lines=newest_combat_lines(all_lines, count),
        entries_read=len(all_lines),
    )


def line_json(line: LogLine) -> dict[str, Any]:
    reply: dict[str, Any] = {"tick": line.tick, "text": line.text}
    if line.battle is not None:
        reply["battle"] = line.battle
    return reply


def pawn_log_json(log: PawnLog) -> dict[str, Any]:
    return {
        "id": log.id,
        "name": log.name,
        "dead": log.dead,
        "lines": [line_json(line) for line in log.lines],
        "entriesRead": log.entries_read,
    }


def format_pawn_log(log: PawnLog) -> str:
    dead = ", dead" if log.dead else ""
    lines = [f"{log.name} ({log.id}){dead}. Combat lines, newest first:"]
    lines.extend(f"  tick {line.tick}: {line.text}" for line in log.lines)
    if not log.lines:
        lines.append(
            f"  none among the {log.entries_read} newest log entries. The game keeps only the newest entries, social chat included, so an older fight may be gone from the log."
        )
    return "\n".join(lines)
