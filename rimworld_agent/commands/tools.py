import argparse
from typing import Any

from rimworld_agent.client import GameClient, load_tool_list
from rimworld_agent.commands.command import Command


def format_tool_arguments(tool: dict[str, Any]) -> str:
    schema = tool.get("inputSchema") or {}
    required = set(schema.get("required") or [])
    lines = [tool["name"], f"  {tool.get('description', '')}", "", "Arguments"]
    for name, spec in (schema.get("properties") or {}).items():
        details = [
            spec.get("type", "any"),
            "required" if name in required else "optional",
        ]
        if "enum" in spec:
            details.append("one of " + ", ".join(map(str, spec["enum"])))
        lines.append(f"  {name} ({', '.join(details)}): {spec.get('description', '')}")
    if not schema.get("properties"):
        lines.append("  none")
    return "\n".join(lines)


def add_arguments(parser: argparse.ArgumentParser) -> None:
    parser.add_argument("tool", nargs="?")
    parser.add_argument(
        "--refresh",
        action="store_true",
        help="Fetch the tool list from the game server again.",
    )


def run(arguments: argparse.Namespace, client: GameClient) -> None:
    tool_list = load_tool_list(refresh=True) if arguments.refresh else client.tool_list
    if arguments.tool is None:
        for tool in tool_list:
            first_line = (
                (tool.get("description") or "").splitlines()[0]
                if tool.get("description")
                else ""
            )
            print(f"{tool['name']}: {first_line[:120]}")
        return
    matching = [tool for tool in tool_list if tool["name"] == arguments.tool]
    if not matching:
        raise SystemExit(
            f"There is no tool named `{arguments.tool}`. Run `uv run rw tools` to list them."
        )
    print(format_tool_arguments(matching[0]))


TOOLS = Command(
    name="tools",
    help="List the game tools, or show one tool's arguments.",
    add_arguments=add_arguments,
    run=run,
)
