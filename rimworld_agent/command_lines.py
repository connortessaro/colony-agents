import json
from typing import Any


def rw_call(tool: str, args: dict[str, Any]) -> str:
    return f"uv run rw call {tool} '{json.dumps(args)}'"


def rw_order(pawn_id: str, target_id: str, text: str) -> str:
    return f'uv run rw order {pawn_id} {target_id} "{text}"'
