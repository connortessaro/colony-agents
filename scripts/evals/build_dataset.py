import argparse
import json
from collections import Counter
from pathlib import Path

from checks import CHECKS
from prompt_facts import read_prompt_facts
from turns import pick_turns, read_turns

HERE = Path(__file__).resolve().parent
DEFAULT_RUNS = Path.home() / "colony-agents" / "data" / "runs"
DEFAULT_OUTPUT = HERE / "overseer_turns.jsonl"


def main() -> None:
    parser = argparse.ArgumentParser(description="Pick recorded overseer turns for the eval dataset.")
    parser.add_argument("--runs", type=Path, default=DEFAULT_RUNS)
    parser.add_argument("--size", type=int, default=40)
    parser.add_argument("--spliced-per-situation", type=int, default=4)
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    options = parser.parse_args()

    turns = read_turns(options.runs)
    picked = pick_turns(turns, options.size, options.spliced_per_situation)
    with open(options.output, "w") as file:
        for turn in picked:
            file.write(json.dumps({
                "id": turn.id,
                "run": turn.run,
                "tick": turn.tick,
                "situation": turn.situation,
                "prompt": turn.prompt,
                "recorded_model": turn.model,
                "recorded_action": turn.action,
            }) + "\n")

    applying = Counter(
        check.name
        for turn in picked
        for check in CHECKS
        if check.applies(read_prompt_facts(turn.prompt))
    )
    spliced = sum(1 for turn in picked if turn.situation)
    print(f"{len(turns)} recorded overseer turns, {len(picked)} picked ({spliced} with a situation spliced in), written to {options.output}")
    for check in CHECKS:
        print(f"  {check.name}: applies to {applying[check.name]}")


if __name__ == "__main__":
    main()
