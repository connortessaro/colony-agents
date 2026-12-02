from datetime import datetime
from typing import Any

from rimworld_agent.client import GameRefused, GameServerError
from rimworld_agent.state import ToolCaller

SAVE_TIME_FORMAT = "%Y-%m-%d %H:%M"


class SaveNotWritten(GameServerError):
    def __init__(self, name: str, reason: str, file_time: str | None):
        self.name = name
        self.file_time = file_time
        super().__init__(f'save "{name}" failed: {reason}')


def save_and_check(
    client: ToolCaller, name: str, save_started: datetime
) -> dict[str, Any]:
    try:
        client.call_tool("save_game", {"name": name})
    except GameRefused as refused:
        if not refused.reply.get("overwriteWarning"):
            raise
        existing = refused.reply.get("existingSavedAt")
        raise SaveNotWritten(
            name,
            f"a save with that name already exists from {existing}. Use a new name.",
            existing,
        ) from refused

    saves = client.call_tool("load_game", {}).get("saves") or []
    matching = [save for save in saves if save["name"].casefold() == name.casefold()]
    if not matching:
        raise SaveNotWritten(
            name, "the game's save list has no file with that name.", None
        )

    file_time = matching[0]["savedAt"]
    minute_the_save_started = save_started.replace(second=0, microsecond=0)
    if datetime.strptime(file_time, SAVE_TIME_FORMAT) < minute_the_save_started:
        raise SaveNotWritten(
            name,
            f"the file on disk is from {file_time}, before this save started at {minute_the_save_started.strftime(SAVE_TIME_FORMAT)}.",
            file_time,
        )
    return {"ok": True, "saved": name, "fileTime": file_time}
