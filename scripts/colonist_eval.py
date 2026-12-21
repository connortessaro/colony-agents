"""Send each written colonist situation to a model, the way the mod would, and report how often the model picks a sensible tool."""

import argparse
import json
import os
import subprocess
import sys
import time
import urllib.error
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass

import game
import run_game
from colonist_situations import SITUATIONS

REQUEST_TOOL_PROJECT = os.path.join(game.PROJECT_FOLDER, "mods", "ColonyAgents", "Tools", "ColonistRequest")
EVAL_RESULTS_FOLDER = os.path.join(run_game.COLONY_AGENTS_FOLDER, "evals")
DEFAULT_SAMPLES_PER_SITUATION = 3
MODEL_CALLS_AT_ONCE = 4
MOST_ATTEMPTS_PER_CALL = 6
SECONDS_TO_WAIT_FOR_A_REPLY = 120


@dataclass(frozen=True)
class ToolChoice:
    tool: str
    arguments: dict


USER_DOTNET_FOLDER = os.path.join(os.path.expanduser("~"), ".dotnet")


def dotnet_command_and_environment():
    user_install = os.path.join(USER_DOTNET_FOLDER, "dotnet")
    if os.path.exists(user_install):
        return user_install, {**os.environ, "DOTNET_ROOT": USER_DOTNET_FOLDER}
    return "dotnet", dict(os.environ)


def request_bodies(situations, base_url, model):
    """The request the mod would send for each situation, built by the mod's own Core code."""
    dotnet, environment = dotnet_command_and_environment()
    given = [{"perception": situation.perception, "memory": situation.memory} for situation in situations]
    finished = subprocess.run(
        [dotnet, "run", "--project", REQUEST_TOOL_PROJECT, "--", base_url, model],
        input=json.dumps(given),
        capture_output=True,
        text=True,
        env=environment,
    )
    if finished.returncode != 0:
        raise SystemExit(f"STOPPED: the request tool failed: {(finished.stderr or finished.stdout)[-2000:]}")
    return json.loads(finished.stdout)


def tool_choice_in(reply):
    """The first tool call in a chat completions reply, or None when the model answered with text alone."""
    message = (reply.get("choices") or [{}])[0].get("message") or {}
    calls = message.get("tool_calls") or []
    if not calls:
        return None
    function = calls[0].get("function") or {}
    try:
        arguments = json.loads(function.get("arguments") or "{}")
    except json.JSONDecodeError:
        arguments = {}
    return ToolChoice(function.get("name", ""), arguments if isinstance(arguments, dict) else {})


def argument_fits(given, wanted):
    """A wanted argument is a text the given one must contain, or a tuple of texts it must contain one of, ignoring case."""
    alternatives = (wanted,) if isinstance(wanted, str) else wanted
    return any(alternative.lower() in str(given).lower() for alternative in alternatives)


def is_sensible(situation, choice):
    if choice is None or choice.tool not in situation.sensible_tools:
        return False
    required = situation.sensible_tools[choice.tool]
    return all(argument_fits(choice.arguments.get(argument, ""), wanted) for argument, wanted in required.items())


def is_rate_limit(status, said):
    return status == 429 and "rate limit" in said.lower()


def seconds_before_retry(error, attempt):
    retry_after = error.headers.get("Retry-After") if error.headers else None
    return float(retry_after) if retry_after and retry_after.replace(".", "", 1).isdigit() else 2.0 * 2**attempt


def ask_model(body, base_url, api_key):
    request = urllib.request.Request(
        base_url.rstrip("/") + "/chat/completions",
        data=json.dumps(body).encode(),
        headers={"Content-Type": "application/json", "Authorization": f"Bearer {api_key}"},
    )
    for attempt in range(MOST_ATTEMPTS_PER_CALL):
        try:
            with urllib.request.urlopen(request, timeout=SECONDS_TO_WAIT_FOR_A_REPLY) as response:
                return json.loads(response.read())
        except urllib.error.HTTPError as error:
            said = error.read()[:500].decode(errors="replace")
            if not is_rate_limit(error.code, said) or attempt == MOST_ATTEMPTS_PER_CALL - 1:
                raise SystemExit(f"STOPPED: the model service answered HTTP {error.code}: {said}")
            time.sleep(seconds_before_retry(error, attempt))
    raise AssertionError("unreachable: the last attempt returns or stops")


def sample_record(situation, reply):
    choice = tool_choice_in(reply)
    message = (reply.get("choices") or [{}])[0].get("message") or {}
    return {
        "situation": situation.name,
        "tool": choice.tool if choice else None,
        "arguments": choice.arguments if choice else {},
        "text": (message.get("content") or "")[:300],
        "sensible": is_sensible(situation, choice),
    }


def evaluate(model, situations, settings, samples):
    bodies = request_bodies(situations, settings["baseUrl"], model)
    jobs = [(situation, body) for situation, body in zip(situations, bodies) for _ in range(samples)]
    with ThreadPoolExecutor(MODEL_CALLS_AT_ONCE) as pool:
        replies = list(pool.map(lambda job: ask_model(job[1], settings["baseUrl"], settings["apiKey"]), jobs))
    return [sample_record(situation, reply) for (situation, _), reply in zip(jobs, replies)]


def pass_rate(records):
    return sum(record["sensible"] for record in records) / len(records) if records else 0.0


def report_lines(model, situations, records):
    lines = []
    for situation in situations:
        mine = [record for record in records if record["situation"] == situation.name]
        chosen = ", ".join(record["tool"] or "no tool" for record in mine)
        verdict = "PASS" if all(record["sensible"] for record in mine) else "FAIL"
        lines.append(f"{verdict} {situation.name}: {sum(record['sensible'] for record in mine)}/{len(mine)} sensible; chose {chosen}; sensible: {', '.join(situation.sensible_tools)}")
    passed = sum(record["sensible"] for record in records)
    lines.append(f"pass rate for {model}: {passed}/{len(records)} = {pass_rate(records):.0%}")
    return lines


def write_results(model, samples, records):
    os.makedirs(EVAL_RESULTS_FOLDER, exist_ok=True)
    stamp = time.strftime("%Y%m%d-%H%M%S")
    path = os.path.join(EVAL_RESULTS_FOLDER, f"colonist-eval-{model.replace('/', '_')}-{stamp}.json")
    results = {
        "model": model,
        "revision": run_game.git_output("rev-parse", "HEAD"),
        "uncommittedChanges": bool(run_game.git_output("status", "--porcelain")),
        "samplesPerSituation": samples,
        "passRate": pass_rate(records),
        "samples": records,
    }
    with open(path, "w") as results_file:
        json.dump(results, results_file, indent=2)
    return path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--models", help="comma-separated models on the configured service; the configured model when left out")
    parser.add_argument("--samples", type=int, default=DEFAULT_SAMPLES_PER_SITUATION, help="calls per situation, since the mod samples at temperature 0.6")
    parser.add_argument("--situation", help="run only the situations whose name contains this text")
    arguments = parser.parse_args()
    settings = run_game.read_conf_values(run_game.MODEL_SETTINGS_PATH)
    missing = [key for key in ("baseUrl", "apiKey", "model") if not settings.get(key)]
    if missing:
        raise SystemExit(f"STOPPED: {run_game.MODEL_SETTINGS_PATH} lacks {', '.join(missing)}")
    situations = [situation for situation in SITUATIONS if not arguments.situation or arguments.situation in situation.name]
    if not situations:
        raise SystemExit(f"STOPPED: no situation name contains {arguments.situation!r}")
    models = arguments.models.split(",") if arguments.models else [settings["model"]]
    for model in models:
        records = evaluate(model, situations, settings, arguments.samples)
        print("\n".join(report_lines(model, situations, records)))
        print(f"results in {write_results(model, arguments.samples, records)}")


if __name__ == "__main__":
    sys.exit(main())
