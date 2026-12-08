import argparse
import math
from pathlib import Path

from inspect_ai import eval
from inspect_ai.log import EvalLog, read_eval_log
from inspect_ai.model import get_model

from checks import CHECKS, MOST_ORDERS_PER_TURN
from overseer_eval import overseer_task
from overseer_request import load_overseer_request

HERE = Path(__file__).resolve().parent
CONF_FILE = Path.home() / ".colony-agents.conf"
LOG_FOLDER = HERE / "logs"


def read_conf(path: Path) -> dict[str, str]:
    settings = {}
    for line in path.read_text().splitlines():
        key, separator, value = line.partition("=")
        if separator and key.strip():
            settings[key.strip()] = value.strip()
    return settings


def check_cell(values: list[float]) -> str:
    if not values:
        return "-"
    return f"{sum(values) / len(values):.2f} ({sum(values):g}/{len(values)})"


def is_scored(value: float | None) -> bool:
    return value is not None and not math.isnan(value)


def results_table(logs: list[EvalLog]) -> str:
    situation_checks = [check.name for check in CHECKS if check.rare_situation]
    header = [
        "model", "replies", "errors", *[check.name for check in CHECKS],
        "all situations", f"over {MOST_ORDERS_PER_TURN} calls", "mean latency s",
    ]
    rows = [header]
    samples_by_model: dict[str, list] = {}
    for log in logs:
        samples_by_model.setdefault(log.eval.model.split("/")[-1], []).extend(log.samples or [])
    for model, samples in samples_by_model.items():
        scores = [sample.scores["overseer_checks"] for sample in samples if sample.scores and "overseer_checks" in sample.scores]
        scored = [score.value for score in scores]
        over_cap = sum(1 for score in scores if (score.metadata or {}).get("tool_calls", 0) > MOST_ORDERS_PER_TURN)
        latencies = [sample.output.time for sample in samples if sample.output and sample.output.time]
        cells = [
            check_cell([value[check.name] for value in scored if is_scored(value.get(check.name))])
            for check in CHECKS
        ]
        situations = check_cell([value[name] for value in scored for name in situation_checks if is_scored(value.get(name))])
        rows.append([
            model,
            str(len(samples)),
            str(sum(1 for sample in samples if sample.error)),
            *cells,
            situations,
            str(over_cap),
            f"{sum(latencies) / len(latencies):.1f}" if latencies else "-",
        ])
    widths = [max(len(row[column]) for row in rows) for column in range(len(header))]
    lines = [" | ".join(cell.ljust(width) for cell, width in zip(row, widths)) for row in rows]
    lines.insert(1, "-+-".join("-" * width for width in widths))
    return "\n".join(lines)


def main() -> None:
    parser = argparse.ArgumentParser(description="Score overseer replies to recorded turns, one run per model.")
    parser.add_argument("models", nargs="*", help="model names on the configured endpoint; default is the model in the conf file")
    parser.add_argument("--limit", type=int, default=None, help="score only the first N turns")
    parser.add_argument("--epochs", type=int, default=1, help="replies per turn and model")
    parser.add_argument("--max-connections", type=int, default=4, help="requests in flight per model")
    parser.add_argument("--max-tasks", type=int, default=3, help="models run at the same time")
    parser.add_argument("--table", nargs="+", type=Path, metavar="LOG", help="print the table for finished logs and stop")
    options = parser.parse_args()

    if options.table:
        print(results_table([read_eval_log(str(path)) for path in options.table]))
        return

    conf = read_conf(CONF_FILE)
    names = options.models or [conf["model"]]
    request = load_overseer_request(conf["baseUrl"])
    models = [
        get_model(
            f"openai-api/zai/{name}",
            base_url=conf["baseUrl"],
            api_key=conf["apiKey"],
            strict_tools=False,
            stream=False,
        )
        for name in names
    ]
    logs = eval(
        overseer_task(request),
        model=models,
        log_dir=str(LOG_FOLDER),
        limit=options.limit,
        epochs=options.epochs,
        max_connections=options.max_connections,
        max_tasks=options.max_tasks,
        fail_on_error=False,
    )
    print(results_table(logs))


if __name__ == "__main__":
    main()
