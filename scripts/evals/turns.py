import json
from dataclasses import dataclass, replace
from pathlib import Path

from checks import CHECKS
from prompt_facts import read_prompt_facts
from situations import SITUATIONS, splice

CURRENT_FORMAT_MARKER = "Weapons lying on the home map:"


@dataclass(frozen=True)
class RecordedTurn:
    run: str
    tick: int
    prompt: str
    model: str
    action: str
    situation: str = ""

    @property
    def id(self) -> str:
        recorded = f"{self.run}-{self.tick}"
        return f"{recorded}-{self.situation}" if self.situation else recorded


def read_turns(runs_folder: Path) -> list[RecordedTurn]:
    turns = []
    for minds in sorted(runs_folder.glob("*/minds.jsonl")):
        for line in minds.read_text().splitlines():
            try:
                record = json.loads(line)
            except json.JSONDecodeError:
                continue
            if record.get("colonist") != "Overseer":
                continue
            turns.append(RecordedTurn(
                run=minds.parent.name,
                tick=record["tick"],
                prompt=record["prompt"],
                model=record.get("model", ""),
                action=record.get("action", ""),
            ))
    return turns


def is_hard_case(turn: RecordedTurn) -> bool:
    facts = read_prompt_facts(turn.prompt)
    recorded_orders = {order.strip() for order in turn.action.split(";")}
    repeated_a_refused_order = bool(recorded_orders & set(facts.refused_orders))
    return repeated_a_refused_order or any(check.rare_situation and check.applies(facts) for check in CHECKS)


def evenly_spaced(turns: list[RecordedTurn], count: int) -> list[RecordedTurn]:
    if count <= 0 or not turns:
        return []
    if count >= len(turns):
        return list(turns)
    step = len(turns) / count
    return [turns[int(index * step)] for index in range(count)]


def spliced_turns(calm: list[RecordedTurn], per_situation: int) -> list[RecordedTurn]:
    preferred = evenly_spaced(calm, per_situation * len(SITUATIONS))
    unused = preferred + [turn for turn in calm if turn not in preferred]
    spliced = []
    for round_number in range(per_situation):
        for situation in SITUATIONS:
            for base in list(unused):
                prompt = splice(base.prompt, situation, round_number)
                if prompt is not None:
                    unused.remove(base)
                    spliced.append(replace(base, prompt=prompt, action="", situation=situation))
                    break
    return spliced


def pick_turns(turns: list[RecordedTurn], size: int, spliced_per_situation: int = 0) -> list[RecordedTurn]:
    seen_prompts = set()
    unique = []
    for turn in turns:
        if turn.prompt not in seen_prompts:
            seen_prompts.add(turn.prompt)
            unique.append(turn)
    hard = [turn for turn in unique if is_hard_case(turn)]
    rest = [turn for turn in unique if turn not in hard]
    current = [turn for turn in rest if CURRENT_FORMAT_MARKER in turn.prompt]
    old = [turn for turn in rest if CURRENT_FORMAT_MARKER not in turn.prompt]
    spliced = spliced_turns(current, spliced_per_situation)
    spliced_bases = {(turn.run, turn.tick) for turn in spliced}
    current = [turn for turn in current if (turn.run, turn.tick) not in spliced_bases]
    room = max(size - len(hard) - len(spliced), 0)
    fill = evenly_spaced(current, room)
    fill += evenly_spaced(old, room - len(fill))
    return sorted(hard + spliced + fill, key=lambda turn: (turn.run, turn.tick, turn.situation))
