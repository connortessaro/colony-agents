import json
import re
from collections.abc import Callable
from dataclasses import dataclass
from typing import Any

from rimworld_agent.client import ToolCaller
from rimworld_agent.game_facts import HIDDEN_BLOOD_LOSS_SEVERITY, HOURS_PER_DAY
from rimworld_agent.pawn_log import log_call, newest_combat_lines, read_log_lines

FIRST_NUMBER = re.compile(r"-?\d+(?:\.\d+)?")
BLOOD_LOSS_LABEL = "Blood loss"
PAWN_ID_PLACEHOLDER = "PAWN_ID"
LABEL_WIDTH = 26
PAWN_COLUMN_WIDTH = 30
RECENT_COMBAT_COUNT = 3

FactValue = float | str | None


@dataclass(frozen=True)
class Fact:
    value: FactValue
    source: str


@dataclass(frozen=True)
class PawnFacts:
    id: str
    name: str
    health_percent: Fact
    move_speed: Fact
    bleed_rate_per_day: Fact
    blood_loss_severity: Fact
    hours_to_death_from_bleeding: Fact
    weapon: Fact
    melee_damage_per_second: Fact
    melee_armor_penetration_percent: Fact
    melee_dodge_chance_percent: Fact
    shooting_accuracy_percent: Fact
    sharp_armor_percent: Fact
    recent_combat: tuple[str, ...]

    @property
    def bleeding(self) -> bool:
        return bool(self.bleed_rate_per_day.value)


def pawn_calls(pawn_id: str) -> dict[str, tuple[str, dict[str, Any]]]:
    return {
        "speed": ("get_info_card", {"id": pawn_id, "stat": "MoveSpeed"}),
        "card": ("get_info_card", {"id": pawn_id}),
        "health": ("get_pawn", {"id": pawn_id, "tab": "health"}),
        "gear": ("get_pawn", {"id": pawn_id, "tab": "gear"}),
        "log": log_call(pawn_id),
    }


def call_text(call: tuple[str, dict[str, Any]]) -> str:
    tool, args = call
    return f"{tool} {json.dumps(args)}"


def card_stat_source(card_call: tuple[str, dict[str, Any]], label: str) -> str:
    return f'{call_text(card_call)}, the stat labeled "{label}"'


def fact_sources(pawn_id: str) -> dict[str, str]:
    calls = pawn_calls(pawn_id)
    return {
        "healthPercent": f"{call_text(calls['health'])}, field overallHealthPercent",
        "moveSpeedCellsPerSecond": f"{call_text(calls['speed'])}, field value",
        "bleedRatePerDay": f"{call_text(calls['health'])}, field bleedRatePerDay, which the game leaves out when the pawn does not bleed",
        "bloodLossSeverity": f'{call_text(calls["health"])}, the severity of the hediff labeled "{BLOOD_LOSS_LABEL}", which the game hides below {HIDDEN_BLOOD_LOSS_SEVERITY:g}',
        "hoursToDeathFromBleeding": "(1 - bloodLossSeverity) / bleedRatePerDay * 24, the formula of RimWorld's HealthUtility.TicksUntilDeathDueToBloodLoss",
        "weapon": f"{call_text(calls['gear'])}, the label of the first equipment item",
        "meleeDamagePerSecond": card_stat_source(calls["card"], "Melee DPS"),
        "meleeArmorPenetrationPercent": card_stat_source(
            calls["card"], "Melee armor penetration"
        ),
        "meleeDodgeChancePercent": card_stat_source(
            calls["card"], "Melee dodge chance"
        ),
        "shootingAccuracyPercent": card_stat_source(calls["card"], "Shooting accuracy"),
        "sharpArmorPercent": card_stat_source(calls["card"], "Armor - Sharp")
        + ". The card shows natural armor only, not armor from apparel.",
        "recentCombat": f"{call_text(calls['log'])}, the {RECENT_COMBAT_COUNT} newest entries of type combat",
    }


def first_number(text: Any) -> float | None:
    match = FIRST_NUMBER.search(str(text or ""))
    return float(match.group()) if match else None


def card_stat(card: dict[str, Any], label: str) -> float | None:
    for group in card.get("stats") or []:
        for stat in group.get("stats") or []:
            if stat.get("label") == label:
                return first_number(stat.get("value"))
    return None


def blood_loss_severity(health: dict[str, Any]) -> float | None:
    for hediff in health.get("hediffs") or []:
        if hediff["label"].startswith(BLOOD_LOSS_LABEL):
            return hediff["severity"]
    return None


def hours_to_death(bleed_rate_per_day: float, severity: float | None) -> float | None:
    if bleed_rate_per_day <= 0 or severity is None:
        return None
    return (1 - severity) / bleed_rate_per_day * HOURS_PER_DAY


def read_pawn_facts(client: ToolCaller, pawn_id: str) -> PawnFacts:
    replies = {
        name: client.call_tool(tool, args)
        for name, (tool, args) in pawn_calls(pawn_id).items()
    }
    card = replies["card"]
    health = replies["health"]
    equipment = replies["gear"].get("equipment") or []
    sources = fact_sources(pawn_id)
    bleed_rate = health.get("bleedRatePerDay") or 0.0
    severity = blood_loss_severity(health)

    return PawnFacts(
        id=pawn_id,
        name=health.get("name") or pawn_id,
        health_percent=Fact(
            health.get("overallHealthPercent"), sources["healthPercent"]
        ),
        move_speed=Fact(
            first_number(replies["speed"].get("value")),
            sources["moveSpeedCellsPerSecond"],
        ),
        bleed_rate_per_day=Fact(bleed_rate, sources["bleedRatePerDay"]),
        blood_loss_severity=Fact(severity, sources["bloodLossSeverity"]),
        hours_to_death_from_bleeding=Fact(
            hours_to_death(bleed_rate, severity), sources["hoursToDeathFromBleeding"]
        ),
        weapon=Fact(equipment[0]["label"] if equipment else None, sources["weapon"]),
        melee_damage_per_second=Fact(
            card_stat(card, "Melee DPS"), sources["meleeDamagePerSecond"]
        ),
        melee_armor_penetration_percent=Fact(
            card_stat(card, "Melee armor penetration"),
            sources["meleeArmorPenetrationPercent"],
        ),
        melee_dodge_chance_percent=Fact(
            card_stat(card, "Melee dodge chance"), sources["meleeDodgeChancePercent"]
        ),
        shooting_accuracy_percent=Fact(
            card_stat(card, "Shooting accuracy"), sources["shootingAccuracyPercent"]
        ),
        sharp_armor_percent=Fact(
            card_stat(card, "Armor - Sharp"), sources["sharpArmorPercent"]
        ),
        recent_combat=tuple(
            line.text
            for line in newest_combat_lines(
                read_log_lines(replies["log"]), RECENT_COMBAT_COUNT
            )
        ),
    )


def compare_speed(
    first: PawnFacts, second: PawnFacts
) -> tuple[str | None, float | None]:
    first_speed = first.move_speed.value
    second_speed = second.move_speed.value
    if not isinstance(first_speed, float) or not isinstance(second_speed, float):
        return None, None
    gap = round(abs(first_speed - second_speed), 2)
    if first_speed == second_speed:
        return None, gap
    return (first.id if first_speed > second_speed else second.id), gap


SPEED_GAP_SOURCE = "the difference of the two moveSpeedCellsPerSecond values"


def show_number(pawn: PawnFacts, value: FactValue) -> str:
    return "unknown" if value is None else f"{value:g}"


def show_percent(pawn: PawnFacts, value: FactValue) -> str:
    return "unknown" if value is None else f"{value:g}%"


def show_speed(pawn: PawnFacts, value: FactValue) -> str:
    return "unknown" if value is None else f"{value:.2f} cells/s"


def show_bleed_rate(pawn: PawnFacts, value: FactValue) -> str:
    return f"{value:g} per day" if pawn.bleeding else "none"


def show_death_time(pawn: PawnFacts, value: FactValue) -> str:
    if not pawn.bleeding:
        return "none"
    return "unknown" if value is None else f"in about {value:.1f} hours"


def show_weapon(pawn: PawnFacts, value: FactValue) -> str:
    return "none" if value is None else str(value)


@dataclass(frozen=True)
class FactRow:
    label: str
    key: str
    fact: Callable[[PawnFacts], Fact]
    show: Callable[[PawnFacts, FactValue], str]

    def shown_for(self, pawn: PawnFacts) -> str:
        return self.show(pawn, self.fact(pawn).value)


FACT_ROWS = (
    FactRow("health", "healthPercent", lambda pawn: pawn.health_percent, show_percent),
    FactRow("move speed", "moveSpeedCellsPerSecond", lambda pawn: pawn.move_speed, show_speed),
    FactRow("bleeding", "bleedRatePerDay", lambda pawn: pawn.bleed_rate_per_day, show_bleed_rate),
    FactRow("blood loss", "bloodLossSeverity", lambda pawn: pawn.blood_loss_severity, show_number),
    FactRow("death from bleeding", "hoursToDeathFromBleeding", lambda pawn: pawn.hours_to_death_from_bleeding, show_death_time),
    FactRow("weapon", "weapon", lambda pawn: pawn.weapon, show_weapon),
    FactRow("melee damage per second", "meleeDamagePerSecond", lambda pawn: pawn.melee_damage_per_second, show_number),
    FactRow("melee armor penetration", "meleeArmorPenetrationPercent", lambda pawn: pawn.melee_armor_penetration_percent, show_percent),
    FactRow("melee dodge chance", "meleeDodgeChancePercent", lambda pawn: pawn.melee_dodge_chance_percent, show_percent),
    FactRow("shooting accuracy", "shootingAccuracyPercent", lambda pawn: pawn.shooting_accuracy_percent, show_percent),
    FactRow("sharp armor", "sharpArmorPercent", lambda pawn: pawn.sharp_armor_percent, show_percent),
)


def fight_json(first: PawnFacts, second: PawnFacts) -> dict[str, Any]:
    faster_id, gap = compare_speed(first, second)
    pawns = []
    for pawn in (first, second):
        facts = {row.key: row.fact(pawn) for row in FACT_ROWS}
        pawns.append(
            {
                "id": pawn.id,
                "name": pawn.name,
                **{key: fact.value for key, fact in facts.items()},
                "recentCombat": list(pawn.recent_combat),
                "from": {
                    **{key: fact.source for key, fact in facts.items()},
                    "recentCombat": fact_sources(pawn.id)["recentCombat"],
                },
            }
        )
    return {
        "pawns": pawns,
        "fasterId": faster_id,
        "speedGapCellsPerSecond": gap,
        "from": {
            "fasterId": SPEED_GAP_SOURCE,
            "speedGapCellsPerSecond": SPEED_GAP_SOURCE,
        },
    }


def show_faster(pawn: PawnFacts, faster_id: str | None, gap: float | None) -> str:
    if gap is None:
        return "unknown"
    if faster_id is None:
        return "same speed"
    return f"yes, by {gap:.2f} cells/s" if pawn.id == faster_id else "no"


def table_line(label: str, first: str, second: str) -> str:
    return f"{label:<{LABEL_WIDTH}}{first:<{PAWN_COLUMN_WIDTH}}{second}".rstrip()


def format_fight(first: PawnFacts, second: PawnFacts) -> str:
    faster_id, gap = compare_speed(first, second)
    lines = [
        table_line("", f"{first.name} ({first.id})", f"{second.name} ({second.id})")
    ]
    for row in FACT_ROWS:
        lines.append(table_line(row.label, row.shown_for(first), row.shown_for(second)))
        if row.key == "moveSpeedCellsPerSecond":
            lines.append(
                table_line(
                    "faster",
                    show_faster(first, faster_id, gap),
                    show_faster(second, faster_id, gap),
                )
            )
    for pawn in (first, second):
        lines.append("")
        lines.append(f"Last combat lines of {pawn.name}, newest first:")
        lines.extend(f"  {text}" for text in pawn.recent_combat)
        if not pawn.recent_combat:
            lines.append("  none in the log")
    lines.append("")
    lines.append(
        f"Where each number comes from. {PAWN_ID_PLACEHOLDER} is the id at the top of each column."
    )
    sources = fact_sources(PAWN_ID_PLACEHOLDER)
    for row in FACT_ROWS:
        lines.append(f"  {row.label}: {sources[row.key]}")
        if row.key == "moveSpeedCellsPerSecond":
            lines.append(f"  faster: {SPEED_GAP_SOURCE}")
    lines.append(f"  last combat lines: {sources['recentCombat']}")
    return "\n".join(lines)
