import json
from pathlib import Path
from typing import Any

import pytest

FIXTURES = Path(__file__).parent / "fixtures"


@pytest.fixture
def tool_list() -> list[dict[str, Any]]:
    return json.loads((FIXTURES / "tools.json").read_text())


@pytest.fixture
def schemas(tool_list: list[dict[str, Any]]) -> dict[str, dict[str, Any]]:
    return {tool["name"]: tool["inputSchema"] for tool in tool_list}
