import json
import subprocess
import sys
from pathlib import Path

import pytest

SCRIPT = Path(__file__).resolve().parent.parent / "scripts" / "keep_playing.py"


def run_hook(repo_root: Path, hook_input: dict[str, object]) -> subprocess.CompletedProcess[str]:
    return subprocess.run(
        [sys.executable, str(SCRIPT)],
        input=json.dumps(hook_input),
        capture_output=True,
        text=True,
        env={"CLAUDE_PROJECT_DIR": str(repo_root)},
    )


@pytest.fixture
def stop_input() -> dict[str, object]:
    return {"session_id": "abc123", "hook_event_name": "Stop", "stop_hook_active": False}


def test_stop_file_lets_the_session_end(tmp_path: Path, stop_input: dict[str, object]):
    (tmp_path / "STOP").touch()

    result = run_hook(tmp_path, stop_input)

    assert result.returncode == 0
    assert result.stdout == ""


def test_without_stop_file_the_hook_blocks_with_a_reason(tmp_path: Path, stop_input: dict[str, object]):
    result = run_hook(tmp_path, stop_input)

    output = json.loads(result.stdout)
    assert result.returncode == 0
    assert output["decision"] == "block"
    assert output["reason"]


def test_a_stop_already_forced_by_the_hook_is_still_blocked(tmp_path: Path, stop_input: dict[str, object]):
    result = run_hook(tmp_path, {**stop_input, "stop_hook_active": True})

    assert json.loads(result.stdout)["decision"] == "block"


def test_stop_file_wins_even_when_the_hook_already_forced_a_stop(tmp_path: Path, stop_input: dict[str, object]):
    (tmp_path / "STOP").touch()

    result = run_hook(tmp_path, {**stop_input, "stop_hook_active": True})

    assert result.stdout == ""


def test_input_that_is_not_json_still_blocks(tmp_path: Path):
    result = subprocess.run(
        [sys.executable, str(SCRIPT)],
        input="not json",
        capture_output=True,
        text=True,
        env={"CLAUDE_PROJECT_DIR": str(tmp_path)},
    )

    assert json.loads(result.stdout)["decision"] == "block"
