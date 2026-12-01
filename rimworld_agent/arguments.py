import difflib
from dataclasses import dataclass
from typing import Any, Literal

ToolSchemas = dict[str, dict[str, Any]]

ArgumentProblemKind = Literal[
    "unknown_tool", "unknown_argument", "missing_argument", "wrong_type", "not_in_enum"
]


@dataclass(frozen=True)
class ArgumentProblem:
    kind: ArgumentProblemKind
    name: str
    message: str
    suggestion: str | None = None

    def __str__(self) -> str:
        if self.suggestion is None:
            return self.message
        return f"{self.message} Did you mean `{self.suggestion}`?"


def value_has_json_type(value: Any, json_type: str) -> bool:
    if json_type == "string":
        return isinstance(value, str)
    if json_type == "integer":
        return isinstance(value, int) and not isinstance(value, bool)
    if json_type == "number":
        return isinstance(value, (int, float)) and not isinstance(value, bool)
    if json_type == "boolean":
        return isinstance(value, bool)
    if json_type == "array":
        return isinstance(value, list)
    if json_type == "object":
        return isinstance(value, dict)
    return True


def closest_match(word: str, options: list[str]) -> str | None:
    matches = difflib.get_close_matches(word, options, n=1, cutoff=0.6)
    return matches[0] if matches else None


def check_arguments(
    tool_name: str, args: dict[str, Any], schemas: ToolSchemas
) -> list[ArgumentProblem]:
    if tool_name not in schemas:
        return [
            ArgumentProblem(
                kind="unknown_tool",
                name=tool_name,
                message=f"There is no tool named `{tool_name}`.",
                suggestion=closest_match(tool_name, list(schemas)),
            )
        ]

    schema = schemas[tool_name]
    properties: dict[str, Any] = schema.get("properties") or {}
    argument_names = list(properties)
    argument_list = ", ".join(argument_names) if argument_names else "none"
    problems: list[ArgumentProblem] = []

    for key, value in args.items():
        if key not in properties:
            problems.append(
                ArgumentProblem(
                    kind="unknown_argument",
                    name=key,
                    message=f"`{tool_name}` has no argument `{key}`. Its arguments are: {argument_list}.",
                    suggestion=closest_match(key, argument_names),
                )
            )
            continue

        expected_type = properties[key].get("type")
        if expected_type is not None and not value_has_json_type(value, expected_type):
            problems.append(
                ArgumentProblem(
                    kind="wrong_type",
                    name=key,
                    message=f"`{key}` must be a {expected_type}, not {type(value).__name__} {value!r}.",
                )
            )
            continue

        allowed_values = properties[key].get("enum")
        if allowed_values is not None and value not in allowed_values:
            problems.append(
                ArgumentProblem(
                    kind="not_in_enum",
                    name=key,
                    message=f"`{key}` must be one of: {', '.join(map(str, allowed_values))}. Got {value!r}.",
                    suggestion=closest_match(
                        str(value), [str(allowed) for allowed in allowed_values]
                    ),
                )
            )

    for key in schema.get("required") or []:
        if key not in args:
            problems.append(
                ArgumentProblem(
                    kind="missing_argument",
                    name=key,
                    message=f"`{tool_name}` needs the argument `{key}`.",
                )
            )

    return problems
