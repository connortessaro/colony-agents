import json
from pathlib import Path
from typing import Any

from inspect_ai import Task, task
from inspect_ai.dataset import MemoryDataset, Sample
from inspect_ai.model import ChatMessageSystem, ChatMessageUser, GenerateConfig, get_model
from inspect_ai.scorer import Score, Target, mean, scorer
from inspect_ai.solver import Generate, TaskState, solver
from inspect_ai.tool import ToolInfo, ToolParams

from checks import CHECKS, OrderCall, check_reply
from overseer_request import OverseerRequest, load_overseer_request
from prompt_facts import read_prompt_facts

HERE = Path(__file__).resolve().parent
DEFAULT_TURNS = HERE / "overseer_turns.jsonl"
ZAI_CODING_URL = "https://api.z.ai/api/coding/paas/v4"
MOST_SECONDS_PER_ATTEMPT = 180
MOST_RETRIES = 10


def tool_info(tool: dict[str, Any]) -> ToolInfo:
    function = tool["function"]
    parameters = ToolParams.model_validate(function["parameters"])
    parameters.additionalProperties = None
    return ToolInfo(name=function["name"], description=function["description"], parameters=parameters)


def turn_samples(turns_file: Path, system: str) -> MemoryDataset:
    samples = []
    for line in turns_file.read_text().splitlines():
        turn = json.loads(line)
        samples.append(Sample(
            id=turn["id"],
            input=[ChatMessageSystem(content=system), ChatMessageUser(content=turn["prompt"])],
            metadata={
                "situation": turn["situation"],
                "recorded_model": turn["recorded_model"],
                "recorded_action": turn["recorded_action"],
            },
        ))
    return MemoryDataset(samples, name="overseer_turns")


@solver
def one_overseer_turn(tools: list[ToolInfo]):
    async def solve(state: TaskState, generate: Generate) -> TaskState:
        output = await get_model().generate(state.messages, tools=tools, tool_choice="auto")
        state.output = output
        state.messages.append(output.message)
        return state

    return solve


@scorer(metrics={check.name: [mean()] for check in CHECKS})
def overseer_checks(tools: list[dict[str, Any]]):
    async def score(state: TaskState, target: Target) -> Score:
        calls = [
            OrderCall(call.function, None if call.parse_error else call.arguments)
            for call in state.output.message.tool_calls or []
        ]
        return Score(
            value=check_reply(read_prompt_facts(state.user_prompt.text), calls, tools),
            answer="; ".join(f"{call.function} {json.dumps(call.arguments)}" for call in calls) or state.output.completion,
            metadata={"tool_calls": len(calls)},
        )

    return score


def overseer_task(request: OverseerRequest, turns_file: Path = DEFAULT_TURNS) -> Task:
    return Task(
        name="overseer_turns",
        dataset=turn_samples(turns_file, request.system),
        solver=one_overseer_turn([tool_info(tool) for tool in request.tools]),
        scorer=overseer_checks(request.tools),
        config=GenerateConfig(
            temperature=request.temperature,
            max_tokens=request.max_tokens,
            extra_body=request.extra_body or None,
            attempt_timeout=MOST_SECONDS_PER_ATTEMPT,
            max_retries=MOST_RETRIES,
        ),
    )


@task
def overseer_turns(base_url: str = ZAI_CODING_URL, turns_file: str = str(DEFAULT_TURNS)) -> Task:
    return overseer_task(load_overseer_request(base_url), Path(turns_file))
