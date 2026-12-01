from dataclasses import dataclass
from typing import Literal

from rimworld_agent.game_facts import WOOD, cells_between

NUTRITION_PER_COLONIST_PER_DAY = 1.6
SAFE_FOOD_DAYS = 5


@dataclass(frozen=True)
class Thought:
    label: str
    mood_offset: int


@dataclass(frozen=True)
class Trait:
    label: str
    note: str | None


@dataclass(frozen=True)
class Capacity:
    name: str
    percent: int


@dataclass(frozen=True)
class Hediff:
    label: str
    severity: float


@dataclass(frozen=True)
class Colonist:
    id: str
    name: str
    mood: int
    food_percent: int | None
    job: str
    mental_state: str | None
    weapon: str | None
    downed: bool
    x: int | None
    z: int | None
    thoughts: tuple[Thought, ...] = ()
    traits: tuple[Trait, ...] = ()
    low_capacities: tuple[Capacity, ...] = ()
    hediffs: tuple[Hediff, ...] = ()
    drafted: bool = False

    @property
    def negative_thoughts(self) -> list[Thought]:
        return sorted(
            (thought for thought in self.thoughts if thought.mood_offset < 0),
            key=lambda thought: thought.mood_offset,
        )

    @property
    def can_take_orders(self) -> bool:
        return not self.downed and self.mental_state is None


@dataclass(frozen=True)
class Room:
    id: str
    role: str
    cell_count: int
    x: int
    z: int
    temperature: float


@dataclass(frozen=True)
class Hostile:
    id: str
    label: str


@dataclass(frozen=True)
class MaterialNeed:
    label: str
    def_name: str | None
    delivered: int
    needed: int


@dataclass(frozen=True)
class ConstructionSite:
    id: str
    builds: str
    x: int
    z: int
    materials: tuple[MaterialNeed, ...]


@dataclass(frozen=True)
class StockItem:
    def_name: str
    label: str
    count: int


@dataclass(frozen=True)
class ForbiddenItem:
    id: str
    label: str
    def_name: str
    x: int
    z: int


@dataclass(frozen=True)
class PowerProducer:
    def_name: str
    label: str
    count: int
    producing_count: int
    x: int
    z: int


@dataclass(frozen=True)
class Alert:
    label: str
    priority: str
    explanation: str


@dataclass(frozen=True)
class Corpse:
    id: str
    label: str
    x: int
    z: int
    colonist: bool


@dataclass(frozen=True)
class Grave:
    id: str
    x: int
    z: int
    stage: str
    occupant: str | None


@dataclass(frozen=True)
class FuelBuilding:
    id: str
    label: str
    x: int
    z: int
    fuel: float | None
    capacity: float | None
    time_left: str | None


@dataclass(frozen=True)
class Building:
    id: str
    label: str
    def_name: str
    x: int
    z: int


@dataclass(frozen=True)
class PlantCount:
    def_name: str
    label: str
    count: int


@dataclass(frozen=True)
class FoodPlant:
    id: str
    label: str
    x: int
    z: int
    ready: bool
    growth_rate_percent: int | None
    not_growing_reason: str | None

    @property
    def dormant(self) -> bool:
        return not self.ready and self.growth_rate_percent == 0


@dataclass(frozen=True)
class WildAnimal:
    id: str
    kind: str
    x: int
    z: int
    marked_for_hunt: bool
    revenge_percent: int
    manhunter: bool


@dataclass(frozen=True)
class DrugItem:
    id: str | None
    label: str
    def_name: str
    count: int
    x: int | None
    z: int | None
    forbidden: bool


@dataclass(frozen=True)
class GameSnapshot:
    paused: bool
    dialog_open: bool
    date: str
    hour: int
    outdoor_temperature: float
    colonists: tuple[Colonist, ...]
    rooms: tuple[Room, ...]
    hostiles: tuple[Hostile, ...]
    construction_sites: tuple[ConstructionSite, ...]
    stock: tuple[StockItem, ...]
    nutrition_by_def: dict[str, float]
    forbidden_items: tuple[ForbiddenItem, ...]
    power_producers: tuple[PowerProducer, ...]
    alerts: tuple[Alert, ...]
    corpses: tuple[Corpse, ...] = ()
    graves: tuple[Grave, ...] = ()
    fuel_buildings: tuple[FuelBuilding, ...] = ()
    wooden_buildings: tuple[Building, ...] = ()
    trees: tuple[PlantCount, ...] = ()
    food_plants: tuple[FoodPlant, ...] = ()
    wild_animals: tuple[WildAnimal, ...] = ()
    drug_items: tuple[DrugItem, ...] = ()
    base_center: tuple[int, int] | None = None
    hold_areas: frozenset[str] = frozenset()

    def is_food(self, def_name: str) -> bool:
        return self.nutrition_by_def.get(def_name, 0.0) > 0

    def food_days(self) -> float:
        total_nutrition = sum(
            item.count * self.nutrition_by_def.get(item.def_name, 0.0)
            for item in self.stock
        )
        return total_nutrition / (len(self.colonists) * NUTRITION_PER_COLONIST_PER_DAY)

    def food_is_low(self) -> bool:
        return bool(self.colonists) and self.food_days() < SAFE_FOOD_DAYS

    def stock_count(self, def_name: str) -> int:
        return sum(item.count for item in self.stock if item.def_name == def_name)

    def distance_from_base(self, x: int, z: int) -> int | None:
        if self.base_center is None:
            return None
        return cells_between(self.base_center, (x, z))

    def animals_nearest_first(self) -> list[WildAnimal]:
        return sorted(
            self.wild_animals,
            key=lambda animal: self.distance_from_base(animal.x, animal.z) or 0,
        )

    def trees_left(self) -> int:
        return sum(tree.count for tree in self.trees)

    def wood_needed_for_construction(self) -> int:
        return sum(
            max(need.needed - need.delivered, 0)
            for site in self.construction_sites
            for need in site.materials
            if need.def_name == WOOD
        )


ProblemKind = Literal[
    "hostiles",
    "no_hold_area",
    "downed",
    "mental_break",
    "food_runway",
    "cold_room",
    "no_fuel",
    "no_wood",
    "break_risk",
    "mood",
    "unburied",
    "forbidden_useful",
    "missing_materials",
    "alert",
]


@dataclass(frozen=True)
class Problem:
    rank: int
    kind: ProblemKind
    summary: str
    fix: str
