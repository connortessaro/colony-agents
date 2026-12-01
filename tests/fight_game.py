import json
from collections.abc import Callable
from typing import Any

MOVE_OPTION = "Go here"


class FakeFightGame:
    def __init__(self) -> None:
        self.pawns: dict[str, dict[str, Any]] = {}
        self.hostile_rows: list[dict[str, Any]] = []
        self.pawns_not_found: set[str] = set()
        self.refused_orders: dict[str, str] = {}
        self.calls: list[tuple[str, dict[str, Any]]] = []
        self.after_each_wait: Callable[[], None] = lambda: None

    def add_pawn(self, pawn_id: str, x: int, z: int, health: int = 100, job: str = "standing.") -> None:
        self.pawns[pawn_id] = {"id": pawn_id, "x": x, "z": z, "health": health, "job": job, "downed": False, "dead": False}

    def orders_given(self) -> list[tuple[str, str]]:
        return [(args["id"], args["command"]) for tool, args in self.calls if tool == "order_pawn" and "command" in args]

    def answer(self, tool: str, args: dict[str, Any]) -> Any:
        if tool == "get_pawn" and args["id"] in self.pawns_not_found:
            return {"error": "Pawn not found. Provide a valid 'id' or 'name'."}
        if tool == "get_pawn":
            return self.pawns[args["id"]]
        if tool == "list_things":
            return {"things": self.hostile_rows}
        if tool == "draft":
            return {"ok": True}
        if tool == "order_pawn" and "command" not in args:
            if "x" in args:
                return {"ok": True, "options": [{"index": 0, "label": MOVE_OPTION}, {"index": 1, "label": "Prioritize hauling"}]}
            target = args["targetId"]
            return {"ok": True, "options": [{"index": 0, "label": f"Fire at {target}"}, {"index": 1, "label": f"Melee attack {target}"}]}
        if tool == "order_pawn":
            reason = self.refused_orders.get(args["command"])
            return {"ok": True} if reason is None else {"ok": False, "error": reason}
        if tool == "wait_for_event":
            self.after_each_wait()
            return {"ok": True, "event": False, "cause": "timeout", "ticksWaited": round(args["maxGameHours"] * 2500)}
        raise AssertionError(f"the fake fight game has no reply for {tool} {args}")

    def __call__(self, method: str, params: dict[str, Any], timeout_seconds: float) -> dict[str, Any]:
        self.calls.append((params["name"], params["arguments"]))
        reply = self.answer(params["name"], params["arguments"])
        return {"result": {"content": [{"type": "text", "text": json.dumps(reply)}]}}
