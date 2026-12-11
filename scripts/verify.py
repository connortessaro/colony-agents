"""Verify a change in a live RimWorld: build, run the game on the current DLL, play a scripted check against a fake model, write a verdict."""

import argparse
import json
import os
import subprocess
import sys
import time
import urllib.request
from dataclasses import dataclass, field
from typing import Callable

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import game
import run_game
from fake_model import FakeModel

GAME_DLL_PATH = os.path.join(game.PROJECT_FOLDER, "mods", "ColonyAgents", "1.7", "Assemblies", "ColonyAgents.Game.dll")
BUILD_SCRIPT_PATH = os.path.join(game.PROJECT_FOLDER, "mods", "ColonyAgents", "build.sh")
VERDICTS_FOLDER = os.path.join(run_game.COLONY_AGENTS_FOLDER, "verify")
MODEL_OVERRIDE_PATH = os.path.join(run_game.COLONY_AGENTS_FOLDER, "model-override.conf")
GAME_PROCESS_NAME = "RimWorld"
START_DEBUG_GAME_TOOL = "rimworld_rimworld_start_debug_game_ready"
GO_TO_MAIN_MENU_TOOL = "rimworld_rimworld_go_to_main_menu"
LIST_LOGS_TOOL = "rimworld_rimbridge_list_logs"
PLAY_CHUNK_MS = 15000
SECONDS_TO_WAIT_FOR_THE_BRIDGE = 120
MOD_NAME_IN_STACK_TRACES = "ColonyAgents"


@dataclass
class Step:
    name: str
    passed: bool
    detail: str


@dataclass
class CheckRecord:
    steps: list[Step] = field(default_factory=list)

    def expect(self, name, passed, detail):
        self.steps.append(Step(name, bool(passed), detail))
        print(("PASS " if passed else "FAIL ") + name + ": " + detail, flush=True)
        return passed

    @property
    def passed(self):
        return bool(self.steps) and all(step.passed for step in self.steps)


def game_is_stale(game_started_at, dll_modified_at):
    return game_started_at is None or game_started_at < dll_modified_at


def mod_errors(log_entries):
    return [
        entry["Message"]
        for entry in log_entries
        if entry.get("Level") in ("error", "fatal")
        and MOD_NAME_IN_STACK_TRACES in (entry.get("Message", "") + entry.get("StackTrace", ""))
    ]


def decisions_without_errors(records):
    return [record for record in records if not record.get("error")]


def game_process_started_at():
    found = subprocess.run(["pgrep", "-x", GAME_PROCESS_NAME], capture_output=True, text=True)
    process_ids = found.stdout.split()
    if not process_ids:
        return None
    started = subprocess.run(["ps", "-o", "lstart=", "-p", process_ids[0]], capture_output=True, text=True).stdout.strip()
    return time.mktime(time.strptime(started, "%a %b %d %H:%M:%S %Y"))


def gabs_json(tool, arguments):
    body = json.dumps({"jsonrpc": "2.0", "id": 1, "method": "tools/call", "params": {"name": tool, "arguments": arguments}}).encode()
    request = urllib.request.Request(game.GABS_URL, data=body, headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(request, timeout=240) as response:
        result = json.load(response)["result"]
    if "structuredContent" not in result:
        raise SystemExit(f"STOPPED: GABS {tool} gave no structured reply: {json.dumps(result)[:400]}")
    return result["structuredContent"]


def bridge_answers():
    try:
        return "state" in json.loads(game.call_game_tool(game.LIST_COLONISTS_TOOL, {}))
    except (json.JSONDecodeError, OSError, KeyError, TypeError):
        return False


def wait_for_bridge():
    for _ in range(SECONDS_TO_WAIT_FOR_THE_BRIDGE):
        if bridge_answers():
            return
        time.sleep(1)
    raise SystemExit(f"STOPPED: the RimWorld bridge did not answer within {SECONDS_TO_WAIT_FOR_THE_BRIDGE} seconds")


def run_game_on_current_build(profile):
    started_at = game_process_started_at()
    if not game_is_stale(started_at, os.path.getmtime(GAME_DLL_PATH)):
        if not bridge_answers():
            gabs_json("games_connect", {"gameId": game.GAME_ID, "timeout": 60})
        wait_for_bridge()
        return "the running game already has the current DLL"
    if started_at is not None:
        print("restarting RimWorld: the mod DLL is newer than the running game", flush=True)
        game.post_to_gabs("games_stop", {"gameId": game.GAME_ID})
        while game_process_started_at() is not None:
            time.sleep(1)
    else:
        print("starting RimWorld", flush=True)
    started = gabs_json("games_start", {"gameId": game.GAME_ID, "profile": profile, "timeout": 180})
    if not started.get("gabpConnected"):
        raise SystemExit(f"STOPPED: RimWorld started but its bridge did not connect: {json.dumps(started)[:400]}")
    wait_for_bridge()
    return f"started RimWorld ({profile}) on the current DLL"


class LiveGame:
    """One check's view of the running game: what it does to the game, and what the game wrote since the check began."""

    def __init__(self, call_tool, fake):
        self.call_tool = call_tool
        self.fake = fake
        self.minds_log_offset = run_game.log_size(os.path.join(run_game.COLONY_AGENTS_FOLDER, "minds.jsonl"))
        self.log_sequence = self.latest_log_sequence()
        self.decisions = []

    def latest_log_sequence(self):
        entries = self.call_tool(LIST_LOGS_TOOL, {"minimumLevel": "info", "limit": 1000}).get("logs", [])
        return max((entry["Sequence"] for entry in entries), default=0)

    def log_entries_since_start(self):
        return self.call_tool(LIST_LOGS_TOOL, {"afterSequence": self.log_sequence, "minimumLevel": "info", "limit": 1000}).get("logs", [])

    def new_colony(self):
        if game.game_is_loaded(self.call_tool(game.LIST_COLONISTS_TOOL, {})):
            run_game.require_success(self.call_tool(GO_TO_MAIN_MENU_TOOL, {}), "going to the main menu")
        arguments = {"readiness": "visual", "pauseIfNeeded": True, "timeoutMs": 120000}
        run_game.require_success(self.call_tool(START_DEBUG_GAME_TOOL, arguments), "starting a debug colony")
        run_game.wait_for_colonist_then_pause(self.call_tool)

    def load(self, save_name):
        arguments = {"saveName": save_name, "readiness": "visual", "pauseIfNeeded": True, "timeoutMs": 120000}
        run_game.require_success(self.call_tool(game.LOAD_TOOL, arguments), f"loading {save_name}")
        run_game.wait_for_colonist_then_pause(self.call_tool)

    def save(self, save_name):
        run_game.require_success(self.call_tool(run_game.SAVE_TOOL, {"saveName": save_name}), f"saving {save_name}")

    def set_minds(self, on, call_cap=None):
        run_game.set_mod_switches(self.call_tool, on, call_cap)

    def minds_switch_is_on(self):
        settings = self.call_tool(run_game.GET_MOD_SETTINGS_TOOL, {"modId": run_game.MOD_ID})
        return run_game.setting_value(settings, run_game.PAWN_MINDS_SETTING) is True

    def play(self, chunk_ms=PLAY_CHUNK_MS):
        run_game.dismiss_pausing_windows(self.call_tool)
        run_game.require_success(self.call_tool(game.PLAY_FOR_TOOL, {"durationMs": chunk_ms, "speed": "Normal"}), "playing")
        return self.read_new_decisions()

    def play_until(self, done, most_chunks):
        for _ in range(most_chunks):
            self.play()
            if done():
                return True
        return done()

    def read_new_decisions(self):
        records, self.minds_log_offset = run_game.read_new_log_records(
            os.path.join(run_game.COLONY_AGENTS_FOLDER, "minds.jsonl"), self.minds_log_offset
        )
        self.decisions.extend(records)
        return records

    def state(self):
        return run_game.read_state_file(run_game.STATE_FILE_PATH)


def check_smoke(live, record):
    """A fresh colony with minds on asks the fake model and acts on its keep_going answers, with no mod errors."""
    live.new_colony()
    live.set_minds(True)
    live.play_until(lambda: len(decisions_without_errors(live.decisions)) > 0, most_chunks=3)
    answered = decisions_without_errors(live.decisions)
    record.expect("the minds decide", answered, f"{len(answered)} decisions without an error, {len(live.decisions)} in all")
    record.expect(
        "the decisions were carried out",
        answered and all(decision.get("result", "").startswith("Done") for decision in answered),
        "results: " + ", ".join(sorted({decision.get("result", "") for decision in answered})),
    )


def check_stop_per_save(live, record):
    """Milestone 1.1: a refused key stops the minds only in the game that hit it, and the stop survives save and load."""
    other_save, stopped_save = "verify-stop-per-save-other", "verify-stop-per-save-stopped"
    live.new_colony()
    live.save(other_save)
    live.fake.status_to_answer = 401
    live.set_minds(True)
    stopped = live.play_until(lambda: live.state().get("mindsStoppedBecause"), most_chunks=4)
    reason = live.state().get("mindsStoppedBecause", "")
    record.expect("a refused key stops the minds in this game", stopped and "401" in reason, f"state.json says: {reason!r}")
    record.expect("the switch for every game stays on", live.minds_switch_is_on(), "Let AI minds play the colonists is on")
    live.save(stopped_save)

    live.fake.status_to_answer = 200
    live.load(other_save)
    record.expect("another save starts unstopped", live.state().get("mindsStoppedBecause") == "", f"state.json says: {live.state().get('mindsStoppedBecause')!r}")
    decisions_before = len(decisions_without_errors(live.decisions))
    live.play_until(lambda: len(decisions_without_errors(live.decisions)) > decisions_before, most_chunks=3)
    played = len(decisions_without_errors(live.decisions)) - decisions_before
    record.expect("the minds play in another save", played > 0, f"{played} decisions without an error")

    live.load(stopped_save)
    reason = live.state().get("mindsStoppedBecause", "")
    record.expect("the stop survives save and load", "401" in reason, f"state.json says: {reason!r}")
    requests_before = live.fake.requests_received
    live.play()
    asked = live.fake.requests_received - requests_before
    record.expect("the stopped save asks the model nothing", asked == 0, f"{asked} model requests while stopped")


CHECKS: dict[str, Callable[[LiveGame, CheckRecord], None]] = {
    "smoke": check_smoke,
    "stop-per-save": check_stop_per_save,
}


def build():
    finished = subprocess.run([BUILD_SCRIPT_PATH], capture_output=True, text=True)
    if finished.returncode != 0:
        print((finished.stdout + finished.stderr)[-4000:])
        raise SystemExit("STOPPED: the build or a test failed, so no live check ran")
    return "build.sh passed"


def write_verdict(check_name, verdict):
    os.makedirs(VERDICTS_FOLDER, exist_ok=True)
    path = os.path.join(VERDICTS_FOLDER, f"{check_name}-{time.strftime('%Y%m%d-%H%M%S')}.json")
    with open(path, "w") as verdict_file:
        json.dump(verdict, verdict_file, indent=2)
    return path


def run_check(check_name, profile, skip_build):
    setup = [] if skip_build else [build()]
    setup.append(run_game_on_current_build(profile))
    call_tool = game.call_game_tool_json
    original_settings = run_game.all_setting_values(call_tool(run_game.GET_MOD_SETTINGS_TOOL, {"modId": run_game.MOD_ID}))
    fake = FakeModel().start()
    with open(MODEL_OVERRIDE_PATH, "w") as override_file:
        override_file.write(fake.model_file_text())
    record = CheckRecord()
    live = LiveGame(call_tool, fake)
    stopped_because = None
    try:
        CHECKS[check_name](live, record)
    except SystemExit as stop:
        stopped_because = str(stop)
        record.expect("the check ran to its end", False, stopped_because)
    finally:
        os.remove(MODEL_OVERRIDE_PATH)
        run_game.set_mod_switches(
            call_tool,
            original_settings.get(run_game.PAWN_MINDS_SETTING) is True,
            original_settings.get(run_game.CALL_CAP_SETTING),
        )
        call_tool(run_game.PAUSE_TOOL, {})
        fake.stop()
    errors = mod_errors(live.log_entries_since_start())
    record.expect("no mod errors in the game log", not errors, f"{len(errors)} errors" + (f", first: {errors[0][:300]}" if errors else ""))
    changes = run_game.git_output("status", "--porcelain")
    verdict = {
        "check": check_name,
        "passed": record.passed,
        "steps": [step.__dict__ for step in record.steps],
        "setup": setup,
        "fakeModelRequests": fake.requests_received,
        "decisions": len(live.decisions),
        "revision": run_game.git_output("rev-parse", "HEAD"),
        "uncommittedChanges": None if changes is None else changes != "",
    }
    path = write_verdict(check_name, verdict)
    print(("PASSED" if record.passed else "FAILED") + f": {check_name}, verdict in {path}", flush=True)
    return record.passed


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("check", nargs="?", choices=sorted(CHECKS), help="the check to run; leave out to list them")
    parser.add_argument("--visible", action="store_true", help="start RimWorld in a window you can watch instead of hidden")
    parser.add_argument("--no-build", action="store_true", help="skip build.sh, for a re-run with no code change")
    arguments = parser.parse_args()
    if arguments.check is None:
        for name, check in sorted(CHECKS.items()):
            print(f"{name}: {check.__doc__}")
        return
    passed = run_check(arguments.check, "visible" if arguments.visible else "hidden", arguments.no_build)
    sys.exit(0 if passed else 1)


if __name__ == "__main__":
    main()
