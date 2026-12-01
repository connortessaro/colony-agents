import argparse
from collections.abc import Callable
from dataclasses import dataclass

from rimworld_agent.client import GameClient


@dataclass(frozen=True)
class Command:
    name: str
    help: str
    add_arguments: Callable[[argparse.ArgumentParser], None]
    run: Callable[[argparse.Namespace, GameClient], None]
