import json
import os
import sys
from pathlib import Path

REPO_ROOT = Path(os.environ.get("CLAUDE_PROJECT_DIR") or Path(__file__).resolve().parent.parent)

KEEP_PLAYING = (
    "Keep playing. The file STOP does not exist, so the game is not over. "
    "Run `uv run rw state`, fix the problems top to bottom, then let time run with `uv run rw wait` "
    "as AGENTS.md says. "
    "Do not ask the user what to do. To end the session, the user tells you in chat to stop, and then you run `touch STOP` yourself."
)
STOPPED_AGAIN = " You tried to stop again without a game call. Run a `uv run rw` command now."


def read_hook_input(raw: str) -> dict[str, object]:
    try:
        hook_input = json.loads(raw)
    except json.JSONDecodeError:
        return {}
    return hook_input if isinstance(hook_input, dict) else {}


def stop_decision(hook_input: dict[str, object], stop_file_exists: bool) -> dict[str, str] | None:
    if stop_file_exists:
        return None
    reason = KEEP_PLAYING + (STOPPED_AGAIN if hook_input.get("stop_hook_active") else "")
    return {"decision": "block", "reason": reason}


def main() -> None:
    decision = stop_decision(read_hook_input(sys.stdin.read()), (REPO_ROOT / "STOP").exists())
    if decision is not None:
        print(json.dumps(decision))


if __name__ == "__main__":
    main()
