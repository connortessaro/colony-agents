from datetime import datetime
from typing import Any

import pytest

from rimworld_agent.client import GameClient
from rimworld_agent.saves import SaveNotWritten, save_and_check
from tests.conftest import RunRw
from tests.replay import ReplayTransport

SAVE_STARTED = datetime(2026, 12, 1, 14, 2, 41)
SAVE_ARGS = {"name": "pre-raid-day44"}


def save_list(saved_at: str) -> dict[str, Any]:
    return {
        "ok": True,
        "saves": [
            {"name": "autosave-1", "savedAt": "2026-12-01 13:50"},
            {"name": "pre-raid-day44", "savedAt": saved_at},
        ],
    }


def test_a_save_whose_file_is_from_this_minute_passes(
    replay: ReplayTransport, client: GameClient
):
    replay.set_reply("save_game", SAVE_ARGS, {"ok": True, "saved": "pre-raid-day44"})
    replay.set_reply("load_game", {}, save_list("2026-12-01 14:02"))

    result = save_and_check(client, "pre-raid-day44", SAVE_STARTED)

    assert result == {
        "ok": True,
        "saved": "pre-raid-day44",
        "fileTime": "2026-12-01 14:02",
    }
    assert replay.tools_called() == ["save_game", "load_game"]


def test_a_save_whose_file_is_older_than_the_save_fails(
    replay: ReplayTransport, client: GameClient
):
    replay.set_reply("save_game", SAVE_ARGS, {"ok": True, "saved": "pre-raid-day44"})
    replay.set_reply("load_game", {}, save_list("2026-11-30 09:12"))

    with pytest.raises(SaveNotWritten) as failure:
        save_and_check(client, "pre-raid-day44", SAVE_STARTED)

    assert failure.value.file_time == "2026-11-30 09:12"


def test_a_save_missing_from_the_save_list_fails(
    replay: ReplayTransport, client: GameClient
):
    replay.set_reply("save_game", SAVE_ARGS, {"ok": True, "saved": "pre-raid-day44"})
    replay.set_reply("load_game", {}, {"ok": True, "saves": []})

    with pytest.raises(SaveNotWritten) as failure:
        save_and_check(client, "pre-raid-day44", SAVE_STARTED)

    assert failure.value.file_time is None


def test_a_name_that_exists_fails_with_the_old_file_time_and_lists_no_saves(
    replay: ReplayTransport, client: GameClient
):
    replay.set_reply(
        "save_game",
        SAVE_ARGS,
        {
            "ok": False,
            "overwriteWarning": True,
            "name": "pre-raid-day44",
            "existingSavedAt": "2026-11-30 09:12",
        },
    )

    with pytest.raises(SaveNotWritten) as failure:
        save_and_check(client, "pre-raid-day44", SAVE_STARTED)

    assert failure.value.file_time == "2026-11-30 09:12"
    assert replay.tools_called() == ["save_game"]


def test_rw_save_with_an_old_file_exits_1(replay: ReplayTransport, run_rw: RunRw):
    replay.set_reply("save_game", SAVE_ARGS, {"ok": True, "saved": "pre-raid-day44"})
    replay.set_reply("load_game", {}, save_list("2026-11-30 09:12"))

    result = run_rw(["save", "pre-raid-day44"], replay)

    assert result.exit_code == 1
    assert result.out == ""
