from dataclasses import dataclass
from typing import Any

from rimworld_agent.client import GameServerError
from rimworld_agent.state import ToolCaller


@dataclass(frozen=True)
class OrderOption:
    index: int
    label: str
    disabled: bool
    disabled_reason: str | None


class OrderNotChosen(Exception):
    pass


def read_order_options(reply: Any) -> tuple[OrderOption, ...]:
    if not isinstance(reply, dict) or reply.get("ok") is False:
        error = reply.get("error") if isinstance(reply, dict) else reply
        raise GameServerError(f"`order_pawn` could not list the orders: {error}")
    options: list[OrderOption] = []
    for option in reply.get("options") or []:
        if isinstance(option, list):
            options.append(
                OrderOption(
                    index=option[0],
                    label=option[1],
                    disabled=False,
                    disabled_reason=None,
                )
            )
        else:
            options.append(
                OrderOption(
                    index=option["index"],
                    label=option["label"],
                    disabled=bool(option.get("disabled")),
                    disabled_reason=option.get("disabledReason"),
                )
            )
    return tuple(options)


def matching_options(options: tuple[OrderOption, ...], text: str) -> list[OrderOption]:
    wanted = text.casefold()
    exact = [option for option in options if option.label.casefold() == wanted]
    if exact:
        return exact
    return [option for option in options if wanted in option.label.casefold()]


def describe_options(options: tuple[OrderOption, ...]) -> str:
    if not options:
        return "  none: this pawn has no orders for that target"
    return "\n".join(
        f"  {option.label}"
        + (
            f" (disabled: {option.disabled_reason or 'no reason given'})"
            if option.disabled
            else ""
        )
        for option in options
    )


def choose_option(options: tuple[OrderOption, ...], text: str) -> OrderOption:
    matches = matching_options(options, text)
    if not matches:
        raise OrderNotChosen(
            f'No order matches "{text}". Nothing was sent. The orders are:\n{describe_options(options)}'
        )
    if len(matches) > 1:
        raise OrderNotChosen(
            f'"{text}" matches {len(matches)} orders. Nothing was sent. Use more of the label. The matches are:\n{describe_options(tuple(matches))}'
        )
    chosen = matches[0]
    if chosen.disabled:
        raise OrderNotChosen(
            f'The order "{chosen.label}" is disabled: {chosen.disabled_reason or "no reason given"}. Nothing was sent.'
        )
    return chosen


def order_by_text(
    client: ToolCaller, pawn_id: str, target_id: str, text: str, queue: bool = False
) -> Any:
    listing = client.call_tool("order_pawn", {"id": pawn_id, "targetId": target_id})
    chosen = choose_option(read_order_options(listing), text)
    order_args: dict[str, Any] = {
        "id": pawn_id,
        "targetId": target_id,
        "command": chosen.label,
    }
    if queue:
        order_args["queue"] = True
    result = client.call_tool("order_pawn", order_args)
    if isinstance(result, dict) and result.get("ok") is False:
        raise GameServerError(
            f'`order_pawn` did not run "{chosen.label}": {result.get("error")}'
        )
    return result
