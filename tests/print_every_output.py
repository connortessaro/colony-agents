import importlib
import json
import os
import sys
import tempfile
import urllib.request
from contextlib import redirect_stderr, redirect_stdout
from dataclasses import dataclass, field
from io import StringIO
from pathlib import Path
from types import ModuleType
from typing import Any

from rimworld_agent import client
from tests.replay import FIXTURES

CACHE_FOR_THIS_RUN = Path(tempfile.mkdtemp(prefix="rw-pin-cache-"))
TOOL_LIST = json.loads((FIXTURES / "tools.json").read_text())
SMITH = "Human997"
THRUMBO = "Thrumbo114757"
WASP = {
    "id": "Human105790",
    "label": "Wasp<color=#999999FF>, Pirate</color>",
    "def": "Human",
    "hostile": True,
    "x": 127,
    "z": 103,
    "distance": 10,
}
CHOICE_DIALOG = {
    "index": 4,
    "type": "Dialog_NodeTree",
    "forcePause": True,
    "kind": "choice",
    "title": "Refugee chased",
    "text": "A refugee asks to join.",
    "options": [
        {"index": 0, "label": "Accept", "disabled": True, "disabledReason": "no bed"},
        {"index": 1, "label": "Reject"},
    ],
}
COMBAT_ENTRIES = [
    {
        "tick": 4136000,
        "type": "combat",
        "text": "Smith shot Wasp in the torso",
        "battle": "Smith vs Wasp",
    },
    {
        "tick": 4138000,
        "type": "combat",
        "text": "Wasp stepped on a spike trap and was killed",
        "battle": "Smith vs Wasp",
    },
    {"tick": 4137000, "type": "combat", "text": "Wasp hit Smith with knife"},
]


class NoRecordedReply(Exception):
    pass


def recording(name: str) -> list[dict[str, Any]]:
    return json.loads((FIXTURES / name).read_text())


def text_reply(result: Any, is_error: bool = False) -> dict[str, Any]:
    reply: dict[str, Any] = {"content": [{"type": "text", "text": json.dumps(result)}]}
    if is_error:
        reply["isError"] = True
    return {"result": reply}


def reply(
    tool: str, args: dict[str, Any], result: Any, is_error: bool = False
) -> dict[str, Any]:
    return {"tool": tool, "args": args, "reply": text_reply(result, is_error)}


def recorded_result(
    entries: list[dict[str, Any]], tool: str, args: dict[str, Any]
) -> Any:
    for entry in entries:
        if entry["tool"] == tool and entry["args"] == args:
            return json.loads(entry["reply"]["result"]["content"][0]["text"])
    raise NoRecordedReply(f"{tool} {args}")


def request_key(tool: str, args: dict[str, Any]) -> str:
    return tool + " " + json.dumps(args, sort_keys=True)


@dataclass
class Case:
    name: str
    argv: list[str]
    replies: list[dict[str, Any]] = field(default_factory=list)
    any_arguments: dict[str, Any] = field(default_factory=dict)


class FakeServer:
    def __init__(self, case: Case):
        self.replies = {
            request_key(entry["tool"], entry["args"]): entry["reply"]
            for entry in case.replies
        }
        self.any_arguments = case.any_arguments
        self.calls: list[str] = []

    def answer(self, body: dict[str, Any]) -> dict[str, Any]:
        if body["method"] == "tools/list":
            return {"result": {"tools": TOOL_LIST}}
        tool = body["params"]["name"]
        args = body["params"]["arguments"]
        self.calls.append(request_key(tool, args))
        if tool in self.any_arguments:
            return text_reply(self.any_arguments[tool])
        key = request_key(tool, args)
        if key not in self.replies:
            raise NoRecordedReply(key)
        return self.replies[key]

    def urlopen(
        self, request: urllib.request.Request, timeout: float
    ) -> "FakeResponse":
        data = request.data
        assert isinstance(data, bytes)
        return FakeResponse(json.dumps(self.answer(json.loads(data))).encode())


class FakeResponse:
    def __init__(self, body: bytes):
        self.body = body

    def read(self) -> bytes:
        return self.body

    def __enter__(self) -> "FakeResponse":
        return self

    def __exit__(self, *_: object) -> None:
        return None


def empty_the_cache() -> None:
    for path in CACHE_FOR_THIS_RUN.iterdir():
        path.unlink()


def load_rw_with_its_cache_in(folder: Path) -> ModuleType:
    client.CACHE_DIR = folder
    client.TOOLS_CACHE = folder / "tools.json"
    return importlib.import_module("rimworld_agent.cli")


def run_case(cli: ModuleType, case: Case) -> str:
    empty_the_cache()
    server = FakeServer(case)
    stdout = StringIO()
    stderr = StringIO()
    real_urlopen = urllib.request.urlopen
    setattr(urllib.request, "urlopen", server.urlopen)
    sys.argv = ["rw", *case.argv]
    try:
        with redirect_stdout(stdout), redirect_stderr(stderr):
            try:
                cli.main()
                exit_code: object = 0
            except SystemExit as exit_info:
                exit_code = exit_info.code
    finally:
        setattr(urllib.request, "urlopen", real_urlopen)
    lines = [
        "$ rw " + " ".join(case.argv),
        f"exit {exit_code}",
        "--- stdout",
        stdout.getvalue(),
        "--- stderr",
        stderr.getvalue(),
        "--- game calls",
        *server.calls,
    ]
    return "\n".join(lines) + "\n"


def state_replies() -> list[dict[str, Any]]:
    return recording("game_recording.json")


def raid_replies() -> list[dict[str, Any]]:
    colonist_id = recorded_result(state_replies(), "list_colonists", {})["colonists"][
        0
    ]["id"]
    raider = {
        "id": "Human99",
        "label": "raider",
        "def": "Human",
        "hostile": True,
        "x": 1,
        "z": 1,
    }
    return state_replies() + [
        reply(
            "list_things",
            {"category": "pawn", "faction": "hostile", "summary": False},
            {"things": [raider]},
        ),
        reply(
            "list_things",
            {"category": "pawn", "faction": "player"},
            {
                "things": [
                    {
                        "id": colonist_id,
                        "def": "Human",
                        "drafted": False,
                        "x": 1,
                        "z": 1,
                    }
                ]
            },
        ),
        reply(
            "manage_area",
            {"op": "list"},
            {
                "ok": True,
                "areas": [
                    {"label": "Home", "cells": 400},
                    {"label": "hold-Human1", "cells": 9},
                ],
            },
        ),
    ]


def fight_replies(smith_bleeds: bool) -> list[dict[str, Any]]:
    entries = recording("pawn_facts_replies.json") + recording("pawn_log_replies.json")
    entries.append(
        reply("get_pawn", {"id": THRUMBO, "tab": "log"}, {"tab": "log", "entries": []})
    )
    if smith_bleeds:
        health_args = {"id": SMITH, "tab": "health"}
        health = recorded_result(entries, "get_pawn", health_args)
        health["bleedRatePerDay"] = 0.42
        health["hediffs"] = health["hediffs"] + [
            {"label": "Blood loss (minor)", "severity": 0.18}
        ]
        entries.append(reply("get_pawn", health_args, health))
    return entries


def log_replies(with_combat: bool) -> list[dict[str, Any]]:
    entries = recording("pawn_log_replies.json")
    if with_combat:
        log_args = {"id": SMITH, "tab": "log"}
        log = recorded_result(entries, "get_pawn", log_args)
        log["entries"] = log["entries"][:5] + COMBAT_ENTRIES + log["entries"][5:]
        entries.append(reply("get_pawn", log_args, log))
    return entries


def why_replies(drafted_with_hold: bool) -> list[dict[str, Any]]:
    smith_on_map = {
        "id": SMITH,
        "def": "Human",
        "x": 121,
        "z": 111,
        "distance": 0,
        "drafted": drafted_with_hold,
    }
    downed_raider = {**WASP, "id": "Human500", "downed": True, "distance": 3}
    areas = [{"label": "Home", "cells": 400}]
    if drafted_with_hold:
        areas.append({"label": f"hold-{SMITH}", "cells": 12})
    return log_replies(with_combat=True) + [
        reply(
            "list_things",
            {"category": "pawn", "nearId": SMITH, "limit": 1000},
            {"things": [smith_on_map, downed_raider, WASP]},
        ),
        reply("manage_area", {"op": "list"}, {"ok": True, "areas": areas}),
    ]


def hold_replies(area_exists: bool) -> list[dict[str, Any]]:
    corners = {"minX": 118, "minZ": 110, "maxX": 124, "maxZ": 114}
    areas = [{"label": "Home", "cells": 400}]
    if area_exists:
        areas.append({"label": f"hold-{SMITH}", "cells": 9})
    painted = {"ok": True, "areaCellsAfter": 35, "cellsAffected": 35}
    return [
        reply("get_pawn", {"id": SMITH}, {"id": SMITH, "hostilityResponse": "Attack"}),
        reply("manage_area", {"op": "list"}, {"ok": True, "areas": areas}),
        reply(
            "manage_area",
            {"op": "create", "label": f"hold-{SMITH}", **corners},
            painted,
        ),
        reply("manage_area", {"op": "clear", "area": f"hold-{SMITH}"}, {"ok": True}),
        reply(
            "manage_area", {"op": "paint", "area": f"hold-{SMITH}", **corners}, painted
        ),
        reply(
            "manage_area",
            {"op": "delete", "area": f"hold-{SMITH}", "confirm": True},
            {"ok": True},
        ),
        reply("set_allowed_area", {"id": SMITH, "area": f"hold-{SMITH}"}, {"ok": True}),
        reply("set_allowed_area", {"id": SMITH, "area": "unrestricted"}, {"ok": True}),
        reply(
            "set_hostility_response", {"id": SMITH, "response": "Flee"}, {"ok": True}
        ),
    ]


def order_replies(run_result: Any) -> list[dict[str, Any]]:
    run_args = {"id": "Human300", "targetId": "Human45697", "command": "Strip Szilard"}
    return recording("southern_paunberium_replies.json") + [
        reply("order_pawn", run_args, run_result)
    ]


WAIT_ARGS = {"maxGameHours": 2.0, "maxSeconds": 90, "pause": "always"}
STALE_WAIT = {"ok": False, "error": "A wait is already in progress."}
OVERWRITE_WARNING = {
    "ok": False,
    "overwriteWarning": True,
    "name": "pre-raid-auto",
    "existingSavedAt": "2026-11-30 09:12",
    "message": "A save named pre-raid-auto already exists.",
}
COMMAND_NAMES = [
    "state",
    "call",
    "tools",
    "order",
    "wait",
    "save",
    "map",
    "fight",
    "log",
    "why",
    "hold",
]


def every_case() -> list[Case]:
    cases = [
        Case("state", ["state"], state_replies()),
        Case("state-raid", ["state"], raid_replies()),
        Case(
            "wait",
            ["wait", "2"],
            state_replies()
            + [
                reply(
                    "wait_for_event",
                    WAIT_ARGS,
                    {
                        "ok": True,
                        "event": False,
                        "cause": "timeout",
                        "ticksWaited": 5000,
                    },
                )
            ],
        ),
        Case(
            "wait-stale",
            ["wait", "2"],
            [reply("wait_for_event", WAIT_ARGS, STALE_WAIT)],
        ),
        Case(
            "wait-stale-tool-error",
            ["wait", "2"],
            [reply("wait_for_event", WAIT_ARGS, STALE_WAIT, is_error=True)],
        ),
        Case(
            "wait-dialog",
            ["wait", "2"],
            state_replies()
            + [
                reply(
                    "wait_for_event",
                    WAIT_ARGS,
                    {
                        "ok": True,
                        "event": True,
                        "cause": "forcePaused",
                        "ticksWaited": 0,
                    },
                ),
                reply("list_windows", {}, {"ok": True, "windows": [CHOICE_DIALOG]}),
            ],
        ),
        Case(
            "wait-until",
            ["wait", "0.04", "--until", "hostile-within:15"],
            state_replies()
            + [
                reply(
                    "list_things",
                    {"category": "pawn", "limit": 1000},
                    {
                        "things": [
                            {"id": SMITH, "def": "Human", "x": 121, "z": 111},
                            {**WASP, "x": 121, "z": 60},
                        ]
                    },
                )
            ],
            {
                "wait_for_event": {
                    "ok": True,
                    "event": False,
                    "cause": "timeout",
                    "ticksWaited": 50,
                }
            },
        ),
        Case("wait-until-wrong", ["wait", "2", "--until", "fly:2"]),
        Case(
            "call",
            ["call", "get_pawn", json.dumps({"id": SMITH})],
            recording("pawn_log_replies.json"),
        ),
        Case("call-wrong-argument", ["call", "get_pawn", '{"idd": "Human997"}']),
        Case("call-unknown-tool", ["call", "get_pawnn", "{}"]),
        Case("call-not-json", ["call", "get_pawn", "{id}"]),
        Case("call-not-object", ["call", "get_pawn", "[1]"]),
        Case(
            "call-refused-by-game",
            ["call", "save_game", '{"name": "pre-raid-auto"}'],
            [reply("save_game", {"name": "pre-raid-auto"}, OVERWRITE_WARNING)],
        ),
        Case(
            "call-tool-error",
            ["call", "get_pawn", '{"id": "Human0"}'],
            [reply("get_pawn", {"id": "Human0"}, "boom", is_error=True)],
        ),
        Case(
            "call-tool-error-json",
            ["call", "get_pawn", '{"id": "Human0"}'],
            [
                reply(
                    "get_pawn",
                    {"id": "Human0"},
                    {"ok": False, "error": "Pawn not found."},
                    is_error=True,
                )
            ],
        ),
        Case("tools", ["tools"]),
        Case("tools-one", ["tools", "order_pawn"]),
        Case("tools-unknown", ["tools", "order_pawnn"]),
        Case(
            "order",
            ["order", "Human300", "Human45697", "strip"],
            order_replies({"ok": True, "executed": "Strip Szilard"}),
        ),
        Case(
            "order-no-match",
            ["order", "Human300", "Human45697", "rescue"],
            order_replies({"ok": True}),
        ),
        Case(
            "order-many-match",
            ["order", "Human300", "Human45697", "s"],
            order_replies({"ok": True}),
        ),
        Case(
            "order-refused-by-game",
            ["order", "Human300", "Human45697", "strip"],
            order_replies({"ok": False, "error": "Szilard is not reachable"}),
        ),
        Case(
            "save-exists",
            ["save", "pre-raid-auto"],
            [reply("save_game", {"name": "pre-raid-auto"}, OVERWRITE_WARNING)],
        ),
        Case("map", ["map", "121", "110", "6"], recording("area_map_replies.json")),
        Case(
            "map-json",
            ["map", "121", "110", "6", "--json"],
            recording("area_map_replies.json"),
        ),
        Case("fight", ["fight", SMITH, THRUMBO], fight_replies(smith_bleeds=False)),
        Case(
            "fight-bleeding",
            ["fight", SMITH, THRUMBO],
            fight_replies(smith_bleeds=True),
        ),
        Case(
            "fight-json",
            ["fight", SMITH, THRUMBO, "--json"],
            fight_replies(smith_bleeds=True),
        ),
        Case("log", ["log", SMITH], log_replies(with_combat=False)),
        Case(
            "log-combat", ["log", SMITH, "--last", "2"], log_replies(with_combat=True)
        ),
        Case("log-json", ["log", SMITH, "--json"], log_replies(with_combat=True)),
        Case("why", ["why", SMITH], why_replies(drafted_with_hold=False)),
        Case("why-held", ["why", SMITH], why_replies(drafted_with_hold=True)),
        Case(
            "why-json", ["why", SMITH, "--json"], why_replies(drafted_with_hold=False)
        ),
        Case(
            "hold",
            ["hold", SMITH, "124", "114", "118", "110"],
            hold_replies(area_exists=False),
        ),
        Case(
            "hold-again",
            ["hold", SMITH, "124", "114", "118", "110"],
            hold_replies(area_exists=True),
        ),
        Case("hold-off", ["hold", SMITH, "--off"], hold_replies(area_exists=True)),
        Case("hold-wrong", ["hold", SMITH, "118", "110"]),
        Case("help", ["--help"]),
        Case("no-command", []),
    ]
    cases += [Case(f"help-{name}", [name, "--help"]) for name in COMMAND_NAMES]
    return cases


def main() -> None:
    os.environ["COLUMNS"] = "100"
    output_folder = Path(sys.argv[1])
    output_folder.mkdir(parents=True, exist_ok=True)
    cli = load_rw_with_its_cache_in(CACHE_FOR_THIS_RUN)
    for case in every_case():
        (output_folder / f"{case.name}.txt").write_text(run_case(cli, case))
    print(f"Wrote {len(every_case())} outputs to {output_folder}", file=sys.__stdout__)


if __name__ == "__main__":
    main()
