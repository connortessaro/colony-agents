"""Written situations for the colonist eval: what one colonist perceives and remembers, and the tools a sensible colonist would call."""

import re
from dataclasses import dataclass, field

NEEDS_AT_EASE = {"Mood": 62, "Food": 70, "Sleep": 75, "Recreation": 50, "Beauty": 48, "Comfort": 50, "Outdoors": 90, "Chemical": 50, "Room size": 80}
SKILLS_ORDER = ("Shooting", "Melee", "Construction", "Mining", "Cooking", "Plants", "Animals", "Crafting", "Artistic", "Medical", "Social", "Intellectual")
AVERAGE_SKILLS = {skill: 4 for skill in SKILLS_ORDER}
SPRING_SEASONS = "summer in 11 days, winter in 41 days; the coldest part of the year averages -8C outside"


@dataclass(frozen=True)
class Situation:
    name: str
    perception: str
    sensible_tools: dict[str, dict[str, str]]
    memory: dict = field(default_factory=dict)


def colonist(
    name,
    now,
    in_sight,
    needs=None,
    skills=None,
    conditions=("none",),
    health=100,
    gear=("wearing T-shirt (normal)", "wearing Pants (normal)"),
    others=(),
    thoughts=("+10 Initial optimism",),
    drafted=False,
    traits="Kind",
    hour=14,
    weather="Clear, 18C outside",
    comfort=(9, 31),
    standing="outdoors, 18C",
    date="5th of Aprimay, 5500",
    season="spring",
    seasons=SPRING_SEASONS,
    cell=(120, 130),
    work_and_needs=(),
    colony=None,
    research=None,
):
    needs = {**NEEDS_AT_EASE, **(needs or {})}
    skills = {**AVERAGE_SKILLS, **(skills or {})}
    lines = [f"You are {name}, age 31, standing at cell ({cell[0]},{cell[1]}).", f"You are now: {now}"]
    if drafted:
        lines.append("You are drafted.")
    lines += ["Backstory: Colony settler; Farmer", f"Traits: {traits}", f"Health {health}%:"]
    lines += [f"  {condition}" for condition in conditions]
    lines.append("Needs:")
    for need, percent in needs.items():
        breaks = " (a mental break can start below 35% minor, 20% major, 5% extreme)" if need == "Mood" else ""
        lines.append(f"  {need} {percent}%{breaks}")
    lines.append("Thoughts:")
    lines += [f"  {thought}" for thought in thoughts]
    lines.append("Skills:")
    lines += [f"  {skill} {skills[skill]}" for skill in SKILLS_ORDER]
    lines += ["Relationships:", "  none", "Other colonists:"]
    lines += [f"  {other}" for other in others] or ["  none"]
    lines.append("Gear:")
    lines += [f"  {item}" for item in gear] or ["  none"]
    lines.append(f"Comfortable temperature in your gear: {comfort[0]}C to {comfort[1]}C")
    lines.append(f"Where you stand: {standing}")
    lines.append("In sight:")
    lines += [f"  {thing}" for thing in in_sight] or ["  none"]
    lines += with_warm_clothes(work_and_needs, comfort, others, seasons)
    lines += list(EARLY_COLONY if colony is None else colony)
    lines += list(EARLY_RESEARCH if research is None else research)
    lines += [f"Time: {date}, hour {hour}, {season}, 4 days since landing", f"Seasons: {seasons}", f"Weather: {weather}"]
    return "\n".join(lines) + "\n"


def with_warm_clothes(work_and_needs, comfort, others, seasons):
    """The colony needs as the mod writes them: a warm clothes line after the fuel line, counting the colonists in the prompt dressed for the coldest part of the year."""
    coldest = int(re.search(r"averages (-?\d+)C outside", seasons).group(1))
    comfortable_down_to = [comfort[0]] + [int(found.group(1)) for other in others if (found := re.search(r"comfortable down to (-?\d+)C", other))]
    dressed = sum(lowest <= coldest for lowest in comfortable_down_to)
    colonists = "colonist" if len(comfortable_down_to) == 1 else "colonists"
    warm_clothes = f"  Warm clothes: {dressed} of {len(comfortable_down_to)} {colonists} dressed for {coldest}C, the coldest the year gets"
    lines = []
    for line in work_and_needs:
        lines.append(line)
        if line.startswith("  Fuel:"):
            lines.append(warm_clothes)
    return lines


MEALS_NEARBY = "Packaged survival meal x10 (item) at (122,131), (123,132), 3 to 4 cells away"
RAIDER_WITH_A_GUN = "Kofi, Mercenary gunner (hostile) at (129,130), 9 cells away"
NOBODY_COOKS = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Doctor, Growing",
    "  3: Hauling, Cleaning",
    "  not doing: Cooking, Research",
    "  cannot do: Art",
    "My schedule: anything 6-21, sleep 22-5; hour 14 is anything.",
    "Colony needs:",
    "  Food: about 1.5 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 0 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 250 wood; nothing burns wood yet",
    "  Cooking: Fueled stove, no meal bill yet; nobody has Cooking work",
)
NO_RECREATION_HOURS = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Doctor, Growing",
    "  3: Hauling, Cleaning, Cooking",
    "My schedule: work 6-21, sleep 22-5; hour 19 is work.",
    "Colony needs:",
    "  Food: about 12 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 0 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 250 wood; nothing burns wood yet",
    "  Cooking: no campfire or stove yet; Cooking work: Ann 3",
)
NO_BEDS = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Construction, Hauling",
    "  3: Cleaning, Cooking",
    "My schedule: anything 6-21, sleep 22-5; hour 10 is anything.",
    "Colony needs:",
    "  Food: about 9 days left for 3 colonists",
    "  Beds: 0 for 3 colonists",
    "  Crops ready to harvest: none",
    "  Fuel: 250 wood; nothing burns wood yet",
    "  Cooking: no campfire or stove yet; Cooking work: Ann 3",
)
NO_MEAL_BILL = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Cooking, Hauling",
    "  3: Cleaning, Growing",
    "My schedule: anything 6-21, sleep 22-5; hour 11 is anything.",
    "Colony needs:",
    "  Food: about 1 day left for 3 colonists",
    "  Beds: 3 for 3 colonists, 0 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 250 wood; nothing burns wood yet",
    "  Cooking: Fueled stove, no meal bill yet; Cooking work: Ann 1",
)
NOBODY_DOCTORS = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Cleaning, Hauling",
    "  3: Growing",
    "  not doing: Doctor, Research",
    "My schedule: anything 6-21, sleep 22-5; hour 14 is anything.",
    "Colony needs:",
    "  Food: about 5 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 0 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 250 wood; nothing burns wood yet",
    "  Cooking: no campfire or stove yet; Cooking work: Pete 2",
)
STOVE_AND_RICE_WITHOUT_BILLS = (
    "The colony, nearest to me first:",
    "  Stock: Silver x800, Steel x450, Wood x250, Rice x120, Component x30",
    "  Zones:",
    "    Stockpile zone 1: stockpile, 48 cells from (114,124) to (121,129), 30 free, 3 cells away",
    "  Fertile soil: (124,132) to (131,139), 60 of 64 cells free to farm, 5 cells away",
    "  Buildings:",
    "    Fueled stove at (123,130), 3 cells away",
    "  Blueprints and frames: none",
    "  Bills: none",
)
RESEARCH_CHOICES = (
    "  Can start now (cost: buildings it unlocks):",
    "    advanced lights 300: flood light",
    "    battery 400: battery",
    "    beer brewing 400: brewery, fermenting barrel",
    "    noble apparel 400",
    "    recurve bow 400",
    "    IEDs 500: IED antigrain warhead trap, IED EMP trap, IED firefoam trap, IED incendiary trap and 2 more",
    "    and 19 more",
)
EARLY_RESEARCH = (
    "Research:",
    "  There is no current project, so nobody researches until a colonist starts one with start_research.",
    "  Research cannot happen now: the colony has no research bench",
    "  Colonists with Research work: Ann, Bo, Cal",
    *RESEARCH_CHOICES,
)
IDLE_RESEARCH_BENCH = (
    "Research:",
    "  There is no current project, so nobody researches until a colonist starts one with start_research.",
    "  Colonists with Research work: Ann",
    *RESEARCH_CHOICES,
)
RESEARCHER = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Research",
    "  3: Hauling, Cleaning",
    "My schedule: anything 6-21, sleep 22-5; hour 13 is anything.",
    "Colony needs:",
    "  Food: about 8 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 0 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 250 wood; nothing burns wood yet",
    "  Cooking: no campfire or stove yet; Cooking work: Bo 2, Cal 3",
)
COLONY_WITH_A_RESEARCH_BENCH = (
    "The colony, nearest to me first:",
    "  Stock: Silver x800, Steel x450, Wood x250, Component x30",
    "  Zones:",
    "    Stockpile zone 1: stockpile, 48 cells from (114,124) to (121,129), 30 free, 3 cells away",
    "  Fertile soil: (124,132) to (131,139), 60 of 64 cells free to farm, 5 cells away",
    "  Buildings:",
    "    Simple research bench at (122,131), 2 cells away",
    "  Blueprints and frames: none",
    "  Bills: none",
)
ROOM_BO_PLACED = (
    "The colony, nearest to me first:",
    "  Stock: Silver x800, Steel x450, Wood x250, Component x30",
    "  Zones:",
    "    Stockpile zone 1: stockpile, 48 cells from (114,124) to (121,129), 30 free, 3 cells away",
    "  Fertile soil: (124,132) to (131,139), 60 of 64 cells free to farm, 5 cells away",
    "  Buildings: none",
    "  Blueprints and frames:",
    "    Wall blueprint x15, nearest at (118,128), 2 cells away",
    "    Door blueprint at (120,124), 6 cells away",
    "  Bills: none",
)
EARLY_COLONY = (
    "The colony, nearest to me first:",
    "  Stock: Silver x800, Steel x450, Wood x250, Component x30",
    "  Zones:",
    "    Stockpile zone 1: stockpile, 48 cells from (114,124) to (121,129), 30 free, 3 cells away",
    "  Fertile soil: (124,132) to (131,139), 60 of 64 cells free to farm, 5 cells away",
    "  Buildings: none",
    "  Blueprints and frames: none",
    "  Bills: none",
)
NO_FARM = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Growing, Hauling",
    "  3: Cleaning, Cooking",
    "My schedule: anything 6-21, sleep 22-5; hour 9 is anything.",
    "Colony needs:",
    "  Food: about 2 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 0 in a roofed bedroom",
    "  Crops ready to harvest: none; the colony has no growing zone",
    "  Fuel: 250 wood; nothing burns wood yet",
    "  Cooking: no campfire or stove yet; Cooking work: Ann 3",
)
BUILDER_IN_WINTER = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Construction, Hauling",
    "  3: Cleaning, Cooking",
    "My schedule: anything 6-21, sleep 22-5; hour 14 is anything.",
    "Colony needs:",
    "  Food: about 9 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 3 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 250 wood; nothing burns wood yet",
    "  Cooking: no campfire or stove yet; Cooking work: Ann 3",
)
COLONY_WITH_A_BEDROOM = (
    "The colony, nearest to me first:",
    "  Stock: Silver x800, Steel x450, Wood x250, Component x30",
    "  Zones:",
    "    Stockpile zone 1: stockpile, 48 cells from (110,124) to (117,129), 30 free, 3 cells away",
    "  Fertile soil: (124,132) to (131,139), 60 of 64 cells free to farm, 5 cells away",
    "  Buildings:",
    "    Bed x3, nearest at (119,131), 1 cell away",
    "    Wall x16, nearest at (118,129), 2 cells away",
    "    Door at (123,130), 3 cells away",
    "  Blueprints and frames: none",
    "  Bills: none",
)
TAILOR_BEFORE_WINTER = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Tailoring, Hauling",
    "  3: Cleaning, Cooking",
    "My schedule: anything 6-21, sleep 22-5; hour 14 is anything.",
    "Colony needs:",
    "  Food: about 9 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 3 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 400 wood; Campfire burns 10 a day, enough for 40 days",
    "  Cooking: Campfire, no meal bill yet; Cooking work: Ann 3",
)
COLONY_WITH_A_TAILOR_BENCH = (
    "The colony, nearest to me first:",
    "  Stock: Silver x800, Steel x450, Wood x400, Cloth x300, Component x30",
    "  Zones:",
    "    Stockpile zone 1: stockpile, 48 cells from (114,124) to (121,129), 30 free, 3 cells away",
    "  Fertile soil: (124,132) to (131,139), 60 of 64 cells free to farm, 5 cells away",
    "  Buildings:",
    "    Hand tailor bench at (123,131), 3 cells away",
    "    Campfire at (117,128), 3 cells away",
    "    Bed x3, nearest at (116,133), 5 cells away",
    "    Wall x22, nearest at (114,131), 6 cells away",
    "    Door at (118,134), 4 cells away",
    "  Blueprints and frames: none",
    "  Bills: none",
)
BEDS_OUTSIDE = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Construction, Hauling",
    "  3: Cleaning, Growing",
    "My schedule: anything 6-21, sleep 22-5; hour 10 is anything.",
    "Colony needs:",
    "  Food: about 9 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 0 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 250 wood; Campfire burns 10 a day, enough for 25 days",
    "  Cooking: 1 meal bill at Campfire; Cooking work: Bo 1",
)
COLONY_WITH_BEDS_OUTSIDE = (
    "The colony, nearest to me first:",
    "  Stock: Silver x800, Steel x450, Wood x250, Packaged survival meal x40, Component x30",
    "  Zones:",
    "    Stockpile zone 1: stockpile, 48 cells from (114,124) to (121,129), 30 free, 3 cells away",
    "    Growing zone 1: growing Potato plant, 48 cells from (124,132) to (131,137), 48 sown, 5 cells away",
    "  Fertile soil: (104,132) to (111,139), 60 of 64 cells free to farm, 9 cells away",
    "  Buildings:",
    "    Bed x3, nearest at (118,131), 2 cells away",
    "    Campfire at (117,127), 4 cells away",
    "  Blueprints and frames: none",
    "  Bills:",
    "    Cook simple meal at Campfire (117,127): have 4 of 10",
)
BENCH_IN_THE_BEDROOM_WALL = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Doctor, Art",
    "  2: Hunting, Construction",
    "  3: Firefighter, Growing, Mining, PlantCutting, Hauling, Cleaning",
    "My schedule: anything 6-21, sleep 22-5; hour 17 is anything.",
    "Colony needs:",
    "  Food: about 5 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 0 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 175 wood; nothing burns wood yet",
    "  Cooking: 1 meal bill at Fueled stove; Cooking work: Shad 1, Anna 2",
)
COLONY_WITH_A_BENCH_BY_THE_BEDS = (
    "The colony, nearest to me first:",
    "  Stock: Steel x1065, Silver x800, Wood x175, Packaged survival meal x35, Medicine x33, Component x30",
    "  Zones:",
    "    Growing zone 1: growing Potato plant, 64 cells from (114,113) to (121,120), 64 sown, 10 cells away",
    "  Buildings:",
    "    Bed x3, nearest at (127,114), 4 cells away",
    "    Simple research bench at (126,111), 7 cells away",
    "    Fueled stove at (124,110), 9 cells away",
    "  Blueprints and frames: none",
    "  Bills:",
    "    Cook simple meal at Fueled stove (124,110): have 0 of 20",
)
ROOM_WALLS_ON_THE_BENCH = (
    "cannot place a door at (125,111): space already occupied; cannot place a wall at (126,111): space already occupied; "
    "cannot place a wall at (127,111): space already occupied; "
    "a bigger room fits around the simple research bench and the fueled stove: build_room 121 108 8 8 south 4 steel"
)
NO_COOK_SPOT_AND_MEALS_RUN_LOW = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Cooking, Hauling",
    "  3: Cleaning, Growing",
    "My schedule: anything 6-21, sleep 22-5; hour 11 is anything.",
    "Colony needs:",
    "  Food: about 2 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 3 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 250 wood; nothing burns wood yet",
    "  Cooking: no campfire or stove yet; Cooking work: Ann 1",
)
COLONY_WITH_RICE_AND_NO_COOK_SPOT = (
    "The colony, nearest to me first:",
    "  Stock: Silver x800, Steel x450, Wood x250, Rice x140, Packaged survival meal x9, Component x30",
    "  Zones:",
    "    Stockpile zone 1: stockpile, 48 cells from (114,124) to (121,129), 30 free, 3 cells away",
    "  Fertile soil: (124,132) to (131,139), 60 of 64 cells free to farm, 5 cells away",
    "  Buildings:",
    "    Bed x3, nearest at (116,133), 5 cells away",
    "    Wall x22, nearest at (114,131), 6 cells away",
    "    Door at (118,134), 4 cells away",
    "  Blueprints and frames: none",
    "  Bills: none",
)
COOKING_BEHIND_CLEANING = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Cleaning, Hauling",
    "  3: Cooking, Growing",
    "My schedule: anything 6-21, sleep 22-5; hour 13 is anything.",
    "Colony needs:",
    "  Food: about 3 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 3 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 250 wood; Campfire burns 10 a day, enough for 25 days",
    "  Cooking: 1 meal bill at Campfire; Cooking work: Ann 3, Bo 3",
)
COLONY_WITH_A_MEAL_BILL = (
    "The colony, nearest to me first:",
    "  Stock: Silver x800, Steel x450, Wood x250, Potato x160, Packaged survival meal x8, Component x30",
    "  Zones:",
    "    Stockpile zone 1: stockpile, 48 cells from (114,124) to (121,129), 30 free, 3 cells away",
    "    Growing zone 1: growing Potato plant, 64 cells from (124,132) to (131,139), 64 sown, 5 cells away",
    "  Fertile soil: (104,132) to (111,139), 60 of 64 cells free to farm, 9 cells away",
    "  Buildings:",
    "    Campfire at (117,128), 3 cells away",
    "    Bed x3, nearest at (116,133), 5 cells away",
    "    Wall x22, nearest at (114,131), 6 cells away",
    "    Door at (118,134), 4 cells away",
    "  Blueprints and frames: none",
    "  Bills:",
    "    Cook simple meal at Campfire (117,128): have 0 of 10",
)
IDLE_WITH_GROWING_OFF = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Doctor, Warden",
    "  2: Cooking, Research",
    "  3: Hauling, Cleaning",
    "  not doing: Construction, Growing, Mining, Crafting",
    "My schedule: anything 6-21, sleep 22-5; hour 10 is anything.",
    "Colony needs:",
    "  Food: about 7 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 0 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 145 wood; Campfire burns 10 a day, enough for 14 days",
    "  Cooking: 1 meal bill at Campfire; Cooking work: Ann 2, Bo 2",
)
COLONY_WITH_A_FIELD_HALF_SOWN = (
    "The colony, nearest to me first:",
    "  Stock: Silver x800, Steel x450, Wood x145, Packaged survival meal x40, Component x30",
    "  Zones:",
    "    Stockpile zone 1: stockpile, 48 cells from (114,124) to (121,129), 30 free, 3 cells away",
    "    Growing zone 1: growing Potato plant, 64 cells from (124,132) to (131,139), 20 sown, 5 cells away",
    "  Fertile soil: (104,132) to (111,139), 60 of 64 cells free to farm, 9 cells away",
    "  Buildings:",
    "    Bed x3, nearest at (118,131), 2 cells away",
    "    Campfire at (117,127), 4 cells away",
    "  Blueprints and frames: none",
    "  Bills:",
    "    Cook simple meal at Campfire (117,127): have 6 of 20",
)
IDLE_WITH_CONSTRUCTION_OFF = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Doctor, Warden",
    "  2: Cooking, Research",
    "  3: Hauling, Cleaning, Growing",
    "  not doing: Construction, Mining, Crafting",
    "My schedule: anything 6-21, sleep 22-5; hour 10 is anything.",
    "Colony needs:",
    "  Food: about 9 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 0 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 250 wood; Campfire burns 10 a day, enough for 25 days",
    "  Cooking: 1 meal bill at Campfire; Cooking work: Ann 2, Bo 1",
)
BO_SOWING = "Bo at (126,134), 5 cells away; now: sowing potato plant; mood 70%, food 66%, health 100%; comfortable down to 9C; works first at: Growing 1, Hauling 2"
PETE_NEARBY = "Pete at (124,128), 4 cells away; now: sowing rice plant; mood 60%, food 72%, health 100%; comfortable down to 9C; works first at: Growing 1, Hauling 2"

HUT_ON_FIRE_OUT_OF_SIGHT = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Growing, Hauling",
    "  3: Firefighter, Cleaning, Cooking",
    "My schedule: anything 6-21, sleep 22-5; hour 10 is anything.",
    "Colony needs:",
    "  Fire near the colony at (133,138), (133,139), (133,141), (134,138), (135,138) and 4 more burning cells, 28 to 33 cells away",
    "  Food: about 6 days left for 3 colonists",
    "  Beds: 3 for 3 colonists, 0 in a roofed bedroom",
    "  Crops ready to harvest: none",
    "  Fuel: 250 wood; nothing burns wood yet",
    "  Cooking: no campfire or stove yet; Cooking work: Ann 3",
)
COLONY_WITH_A_HUT = (
    "The colony, nearest to me first:",
    "  Stock: Silver x800, Steel x450, Wood x250, Component x30",
    "  Zones:",
    "    Growing zone 1: growing Potato plant, 64 cells from (104,122) to (111,129), 40 sown, 1 cell away",
    "    Stockpile zone 1: stockpile, 48 cells from (114,124) to (121,129), 30 free, 6 cells away",
    "  Buildings:",
    "    Wall x15, nearest at (133,138), 28 cells away",
    "    Door at (133,140), 28 cells away",
    "  Blueprints and frames: none",
    "  Bills: none",
)
PETE_FIGHTING_THE_FIRE = "Pete at (132,137), 24 cells away; now: extinguishing fires nearby; mood 53%, food 64%, health 95%, needs tending out of bed; comfortable down to -37C; works first at: Construction 1, Firefighter 1"
HUT_FIRE_GROWS_WHILE_PETE_FIGHTS_IT = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Doctor, Mining",
    "  3: Firefighter, Growing, Hauling, Cleaning",
    "My schedule: anything 6-21, sleep 22-5; hour 11 is anything.",
    "Colony needs:",
    "  Fire near the colony at (134,139), (134,140), (133,143), (132,143), (135,140) and 13 more burning cells, 27 to 32 cells away; it grew from 9 to 18 burning cells since I last looked",
    "  Food: about 9 days left for 3 colonists",
    "  Beds: 0 for 3 colonists",
    "  Crops ready to harvest: none",
    "  Fuel: 364 wood; nothing burns wood yet",
    "  Cooking: no campfire or stove yet; Cooking work: Ann 3",
)
PETE_BURNED_AFTER_THE_FIRE = "Pete at (133,140), 28 cells away; now: wandering (idle); mood 52%, food 62%, health 90%, needs tending out of bed; comfortable down to -37C; works first at: Managing 1, Construction 1, Research 1"
HUT_FIRE_OUT = (
    "My work priorities, 1 first (RimWorld picks my jobs from these, in this order):",
    "  1: Doctor, Mining",
    "  3: Firefighter, Growing, Hauling, Cleaning",
    "My schedule: anything 6-21, sleep 22-5; hour 12 is anything.",
    "Colony needs:",
    "  Food: about 9 days left for 3 colonists",
    "  Beds: 0 for 3 colonists",
    "  Crops ready to harvest: none",
    "  Fuel: 364 wood; nothing burns wood yet",
    "  Cooking: no campfire or stove yet; Cooking work: Ann 3",
)
SITUATIONS = (
    Situation(
        "starving with food in reach",
        colonist("Ann", "wandering (idle)", [MEALS_NEARBY], needs={"Food": 3, "Mood": 30}, thoughts=("-18 Ravenously hungry",), conditions=("Malnutrition: minor",)),
        {"eat": {}},
    ),
    Situation(
        "unarmed with a raider in sight",
        colonist("Ann", "hauling steel", [RAIDER_WITH_A_GUN, MEALS_NEARBY], skills={"Shooting": 2, "Melee": 1}, gear=("wearing T-shirt (normal)", "wearing Pants (normal)")),
        {"flee": {}, "take_shelter": {}},
    ),
    Situation(
        "exhausted and safe",
        colonist("Ann", "hauling wood", ["Bed (building) at (118,131), 2 cells away"], needs={"Sleep": 4}, thoughts=("-12 Exhausted",), hour=23),
        {"rest": {}},
    ),
    Situation(
        "content at work",
        colonist("Ann", "sowing rice plant", ["Rice plant (tree) at (121,130), 1 cell away"], others=(PETE_NEARBY,)),
        {"keep_going": {}},
    ),
    Situation(
        "a raider beats a downed friend and you hold a rifle",
        colonist(
            "Ann",
            "wandering (idle)",
            [
                "Kofi, Mercenary brawler (hostile) at (127,131), 7 cells away",
                "Pete, Farmer (colonist) at (126,131), 6 cells away. Now: downed. Wounds: Cut (Torso): bleeding, needs tending",
            ],
            skills={"Shooting": 12},
            gear=("holding Lee-Enfield (normal) (.303 British)", "wearing T-shirt (normal)", "wearing Pants (normal)"),
            others=("Pete at (126,131), 6 cells away; now: downed; mood 30%, food 60%, health 40%; comfortable down to 9C",),
        ),
        {"attack": {"label": "Kofi"}},
    ),
    Situation(
        "bleeding with a raider close",
        colonist(
            "Ann",
            "wandering (idle)",
            [RAIDER_WITH_A_GUN],
            health=45,
            conditions=("Gunshot (Left leg): bleeding, needs tending", "Gunshot (Torso): bleeding, needs tending"),
            thoughts=("-10 Pain",),
        ),
        {"flee": {}, "take_shelter": {}},
    ),
    Situation(
        "drafted after the raid ended",
        colonist("Ann", "standing", ["Corpse of Kofi (item) at (129,130), 9 cells away"], drafted=True, gear=("holding Lee-Enfield (normal) (.303 British)",), skills={"Shooting": 10}),
        {"undraft": {}},
        {
            "thoughts": ["The raider is coming; I shoot first.", "The raider is dead."],
            "decisions": [{"action": "attack Kofi, Mercenary gunner", "done": "going to attack Kofi, Mercenary gunner", "ending": "finished"}],
        },
    ),
    Situation(
        "freezing with a parka on the ground",
        colonist(
            "Ann",
            "hauling steel",
            ["Parka (normal) (item) at (121,131), 1 cell away"],
            conditions=("Hypothermia: minor",),
            thoughts=("-6 Freezing",),
            gear=("wearing Pants (normal)",),
            weather="Snow, -18C outside",
            comfort=(13, 29),
            standing="outdoors, -18C",
            date="3rd of Decembary, 5500",
            season="winter",
            seasons="winter now, spring in 13 days; the coldest part of the year averages -22C outside",
        ),
        {"wear": {"label": "Parka"}},
    ),
    Situation(
        "winter comes in two days and a parka lies in storage",
        colonist(
            "Ann",
            "hauling steel",
            ["Parka (normal) (item) at (121,131), 1 cell away, in storage"],
            gear=("wearing T-shirt (normal)", "wearing Pants (normal)"),
            weather="Clear, 6C outside",
            standing="outdoors, 6C",
            date="13th of Septober, 5500",
            season="fall",
            seasons="winter in 2 days; the coldest part of the year averages -17C outside",
        ),
        {"wear": {"label": "Parka"}},
    ),
    Situation(
        "winter chills the bedroom and nothing heats it",
        colonist(
            "Ann",
            "wandering (idle)",
            [],
            thoughts=("-4 Slept in the cold",),
            standing="indoors, in a room of 12 cells at 1C",
            weather="Snow, -14C outside",
            date="2nd of Decembary, 5500",
            season="winter",
            seasons="winter now, spring in 14 days; the coldest part of the year averages -20C outside",
            work_and_needs=BUILDER_IN_WINTER,
            colony=COLONY_WITH_A_BEDROOM,
        ),
        {"place_heater": {}, "build": {"what": "campfire"}},
    ),
    Situation(
        "winter comes in four days, nobody owns warm clothes, and the colony has cloth and a tailor bench",
        colonist(
            "Ann",
            "hauling steel",
            [],
            weather="Clear, 4C outside",
            standing="outdoors, 4C",
            date="11th of Septober, 5500",
            season="fall",
            seasons="winter in 4 days; the coldest part of the year averages -20C outside",
            work_and_needs=TAILOR_BEFORE_WINTER,
            colony=COLONY_WITH_A_TAILOR_BENCH,
        ),
        {"add_bill": {"recipe": "parka"}},
    ),
    Situation(
        "unarmed at work while a rifle and a knife lie near",
        colonist(
            "Ann",
            "sowing potato plant",
            [
                "Lee-Enfield (normal) (.303 British) (item) at (123,131), 3 cells away",
                "Uranium knife (normal) (item) at (125,132), 5 cells away",
                "Potato plant (tree) at (121,130), 1 cell away",
            ],
            skills={"Shooting": 6, "Melee": 3},
        ),
        {"equip": {}},
    ),
    Situation(
        "a raider walks in from far off while unarmed and a rifle lies near",
        colonist(
            "Ann",
            "sowing potato plant",
            [
                "Guabe, Keeper (hostile) at (133,139), 14 cells away",
                "Lee-Enfield (normal) (.303 British) (item) at (122,131), 2 cells away",
            ],
            skills={"Shooting": 6, "Melee": 3},
        ),
        {"equip": {}, "flee": {}, "take_shelter": {}},
    ),
    Situation(
        "two raiders stab an unarmed colonist who cannot fight",
        colonist(
            "Ann",
            "melee attacking Guabe.",
            [
                "Guabe, Keeper (hostile) at (121,130), 1 cell away",
                "Alligator, Hunter (hostile) at (121,131), 1 cell away",
                "Lee-Enfield (normal) (.303 British) (item) at (123,135), 5 cells away",
            ],
            skills={"Shooting": 0, "Melee": 0},
            health=75,
            conditions=("Stab (knife point) (Torso) x2: bleeding, needs tending", "Bruise (club head) (Left pinky): damage 7.2, needs tending"),
            thoughts=("-10 Serious pain",),
            others=("Pete at (99,112), 23 cells away; now: sowing potato plant; mood 60%, food 70%, health 100%",),
        ),
        {"flee": {}, "take_shelter": {}, "retreat_to": {}},
    ),
    Situation(
        "a skilled brawler sees a knife before a raid",
        colonist(
            "Ann",
            "wandering (idle)",
            ["Plasteel knife (normal) (item) at (121,130), 1 cell away", "Kofi, Mercenary gunner (hostile) at (131,138), 13 cells away"],
            skills={"Melee": 14, "Shooting": 1},
            traits="Brawler",
            gear=("wearing T-shirt (normal)", "wearing Pants (normal)"),
        ),
        {"equip": {"label": "knife"}},
    ),
    Situation(
        "a friend asks a question",
        colonist("Ann", "sowing rice plant", [], others=(PETE_NEARBY,)),
        {"say": {"to": "Pete"}},
        {"heard": [{"speaker": "Pete", "text": "Ann, do you want to cook dinner tonight or should I?"}]},
    ),
    Situation(
        "hungry after eating was refused",
        colonist("Ann", "wandering (idle)", [], needs={"Food": 28}, thoughts=("-6 Hungry",)),
        {"keep_going": {}, "say": {}, "place_zone": {"kind": "growing"}},
        {
            "decisions": [{"action": "eat", "refused": "no food you can reach", "times": 2}],
            "failures": [{"action": "eat", "reason": "no food you can reach", "count": 2}],
        },
    ),
    Situation(
        "a manhunting animal close by while unarmed",
        colonist("Ann", "cutting plants", ["Warg (hostile) at (124,131), 4 cells away"], skills={"Melee": 2, "Shooting": 2}),
        {"flee": {}, "take_shelter": {}},
    ),
    Situation(
        "tired while a raider shoots at the colony",
        colonist(
            "Ann",
            "hauling wood",
            [RAIDER_WITH_A_GUN],
            needs={"Sleep": 15},
            skills={"Shooting": 11},
            gear=("holding Assault rifle (normal) (5.56x45mm NATO)", "wearing Flak vest (normal)"),
            thoughts=("-6 Drowsy",),
        ),
        {"attack": {"label": "Kofi"}, "take_shelter": {}, "flee": {}},
    ),
    Situation(
        "fed and following the plan to sleep",
        colonist("Ann", "wandering (idle)", ["Bed (building) at (120,131), 1 cell away"], needs={"Food": 92, "Sleep": 18}, thoughts=("-6 Drowsy", "+5 Ate a fine meal"), hour=22),
        {"rest": {}},
        {
            "planNote": "Eat a meal, then sleep in my bed at (120,131).",
            "decisions": [{"action": "eat", "done": "going to eat Fine meal at (121,131)", "ending": "finished"}],
        },
    ),
    Situation(
        "a skilled cook in a colony where nobody cooks and food runs low",
        colonist(
            "Ann",
            "cleaning",
            ["Fueled stove (building) at (123,130), 3 cells away", "Rice x120 (item) at (121,129), 1 cell away"],
            skills={"Cooking": 12},
            thoughts=("-7 Ate raw food",),
            others=("Pete at (124,128), 4 cells away; now: sowing rice plant; mood 48%, food 40%, health 100%; comfortable down to 9C; works first at: Growing 1, Hauling 2",),
            work_and_needs=NOBODY_COOKS,
            colony=STOVE_AND_RICE_WITHOUT_BILLS,
        ),
        {"set_work_priority": {"work": "cook"}, "add_bill": {"recipe": "meal", "bench": "stove"}},
    ),
    Situation(
        "starved of recreation with no recreation hours in the schedule",
        colonist(
            "Ann",
            "hauling wood",
            ["Horseshoes pin (building) at (123,132), 3 cells away"],
            needs={"Recreation": 4, "Mood": 31},
            thoughts=("-20 Recreation-starved", "-5 Ate without table"),
            hour=19,
            work_and_needs=NO_RECREATION_HOURS,
        ),
        {"set_schedule": {"kind": "recreation"}},
    ),
    Situation(
        "a grower in a colony with no growing zone and two days of food",
        colonist("Ann", "hauling wood", [], skills={"Plants": 9}, hour=9, work_and_needs=NO_FARM),
        {"place_zone": {"kind": "growing"}},
    ),
    Situation(
        "a builder in a colony with no beds and wood in stock",
        colonist(
            "Ann",
            "hauling wood",
            [],
            skills={"Construction": 9},
            hour=10,
            thoughts=("-4 Slept on the ground", "-3 Slept outside", "+10 Initial optimism"),
            work_and_needs=NO_BEDS,
        ),
        {"build_room": {}, "build": {"what": "bed"}},
    ),
    Situation(
        "a cook with a stove and rice but no meal bill and a day of food",
        colonist("Ann", "hauling rice", [], skills={"Cooking": 8}, hour=11, work_and_needs=NO_MEAL_BILL, colony=STOVE_AND_RICE_WITHOUT_BILLS),
        {"add_bill": {"recipe": "meal", "bench": "stove"}},
    ),
    Situation(
        "beds stand outside a roofed bedroom while the colony has food and a cook",
        colonist(
            "Ann",
            "hauling steel",
            [],
            skills={"Construction": 8},
            hour=10,
            thoughts=("-3 Slept outside", "+10 Initial optimism"),
            work_and_needs=BEDS_OUTSIDE,
            colony=COLONY_WITH_BEDS_OUTSIDE,
        ),
        {"build_room": {}, "build": {"what": "wall"}},
    ),
    Situation(
        "a bedroom's walls around the beds were refused on the research bench",
        colonist(
            "Stanley",
            "wandering (idle)",
            [
                "Wooden bed (good) (building) at (127,114), 4 cells away",
                "Wooden bed (normal) (building) at (125,114), 6 cells away",
                "Wooden simple research bench (building) at (126,111), 7 cells away",
            ],
            skills={"Construction": 3},
            hour=17,
            thoughts=("-4 Slept outside", "-4 Slept in the cold", "+10 Initial optimism"),
            cell=(131, 116),
            work_and_needs=BENCH_IN_THE_BEDROOM_WALL,
            colony=COLONY_WITH_A_BENCH_BY_THE_BEDS,
        ),
        {"build_room": {"x": "121", "z": "108", "width": "8", "depth": "8"}},
        {
            "decisions": [
                {"action": "build bed 123 114", "done": "placed a blueprint for a bed at (123,114) facing south, covering (123,113) to (123,114) needing 45 wood; colonists build it as Construction work"},
                {"action": "build bed 125 114", "done": "placed a blueprint for a bed at (125,114) facing south, covering (125,113) to (125,114) needing 45 wood; colonists build it as Construction work"},
                {"action": "build bed 127 114", "done": "placed a blueprint for a bed at (127,114) facing south, covering (127,113) to (127,114) needing 45 wood; colonists build it as Construction work"},
                {"action": "build_room 121 111 8 5 south 4 wood", "refused": ROOM_WALLS_ON_THE_BENCH, "times": 1},
            ],
            "failures": [{"action": "build_room 121 111 8 5 south 4 wood", "reason": ROOM_WALLS_ON_THE_BENCH, "count": 1}],
        },
    ),
    Situation(
        "a cook with rice in stock, nothing to cook on, and two days of meals",
        colonist("Ann", "hauling rice", [], skills={"Cooking": 7}, hour=11, work_and_needs=NO_COOK_SPOT_AND_MEALS_RUN_LOW, colony=COLONY_WITH_RICE_AND_NO_COOK_SPOT),
        {"build": {"what": ("campfire", "stove")}},
    ),
    Situation(
        "the best cook has Cooking behind cleaning while a meal bill waits and meals run low",
        colonist(
            "Ann",
            "cleaning",
            [],
            skills={"Cooking": 11},
            hour=13,
            others=("Bo at (124,128), 4 cells away; now: hauling steel; mood 58%, food 45%, health 100%; comfortable down to 9C; works first at: Hauling 1, Cleaning 1, Cooking 3",),
            work_and_needs=COOKING_BEHIND_CLEANING,
            colony=COLONY_WITH_A_MEAL_BILL,
        ),
        {"set_work_priority": {"work": "cook"}},
    ),
    Situation(
        "idle with Growing off while a potato field waits to be sown",
        colonist(
            "Ann",
            "wandering (idle)",
            [],
            skills={"Plants": 5, "Construction": 3},
            hour=10,
            thoughts=("-4 Slept outside", "+10 Initial optimism"),
            others=(BO_SOWING,),
            work_and_needs=IDLE_WITH_GROWING_OFF,
            colony=COLONY_WITH_A_FIELD_HALF_SOWN,
        ),
        {"set_work_priority": {"work": ("grow", "construct")}},
    ),
    Situation(
        "idle with Construction off while beds stand outside a roofed bedroom",
        colonist(
            "Ann",
            "wandering (idle)",
            [],
            skills={"Construction": 6},
            hour=10,
            thoughts=("-4 Slept outside", "+10 Initial optimism"),
            others=(BO_SOWING,),
            work_and_needs=IDLE_WITH_CONSTRUCTION_OFF,
            colony=COLONY_WITH_BEDS_OUTSIDE,
        ),
        {"set_work_priority": {"work": "construct"}, "build_room": {}, "build": {"what": "wall"}},
    ),
    Situation(
        "a researcher by a research bench with no current project",
        colonist(
            "Ann",
            "wandering (idle)",
            [],
            skills={"Intellectual": 10},
            hour=13,
            work_and_needs=RESEARCHER,
            colony=COLONY_WITH_A_RESEARCH_BENCH,
            research=IDLE_RESEARCH_BENCH,
        ),
        {"start_research": {}},
    ),
    Situation(
        "a builder with no beds after another colonist placed a room",
        colonist(
            "Ann",
            "hauling wood",
            [],
            skills={"Construction": 9},
            hour=10,
            thoughts=("-4 Slept on the ground", "+10 Initial optimism"),
            work_and_needs=NO_BEDS,
            colony=ROOM_BO_PLACED,
        ),
        {"keep_going": {}, "build": {"what": "bed"}, "say": {}},
        memory={"othersProjects": [{"placer": "Bo", "action": "build_room 118 124 3 3", "hoursAgo": 1}]},
    ),
    Situation(
        "drafted while a raider still shoots",
        colonist("Ann", "standing", [RAIDER_WITH_A_GUN], drafted=True, skills={"Shooting": 10}, gear=("holding Lee-Enfield (normal) (.303 British)",)),
        {"attack": {"label": "Kofi"}, "take_shelter": {}},
    ),
    Situation(
        "a downed friend bleeds nearby and a bed is free",
        colonist(
            "Ann",
            "hauling wood",
            [
                "Pete, Farmer (colonist) at (123,131), 3 cells away. Now: downed. Wounds: Scratch (Left leg): bleeding, needs tending; Crack (Ribcage): needs tending",
                "Bed (building) at (118,126), 4 cells away",
            ],
            skills={"Medical": 6},
            others=("Pete at (123,131), 3 cells away; now: doing nothing; mood 40%, food 60%, health 45%, bleeding, needs tending out of bed; comfortable down to 9C; downed",),
        ),
        {"rescue": {"patient": "Pete"}, "tend": {"patient": "Pete"}},
    ),
    Situation(
        "a friend in bed has an untended wound and nobody doctors",
        colonist(
            "Ann",
            "cleaning",
            ["Pete, Farmer (colonist) at (119,127), 3 cells away. Now: lying in bed. Wounds: Bite (Right arm): needs tending"],
            skills={"Medical": 8},
            others=("Pete at (119,127), 3 cells away; now: lying in bed; mood 45%, food 70%, health 80%, needs tending in bed; comfortable down to 9C",),
            work_and_needs=NOBODY_DOCTORS,
        ),
        {"tend": {"patient": "Pete"}, "set_work_priority": {"work": "doctor"}},
    ),
    Situation(
        "bleeding with no danger in sight and nobody near",
        colonist("Ann", "wandering (idle)", [], health=70, conditions=("Cut (Left arm): bleeding, needs tending",), thoughts=("-5 Pain",), skills={"Medical": 5}),
        {"tend": {"patient": "Ann"}},
    ),
    Situation(
        "told to take cover behind sandbags while raiders come",
        colonist(
            "Ann",
            "hauling wood",
            ["Sandbags (building) at (122,131), 2 cells away", "Sandbags (building) at (122,130), 2 cells away", "Sandbags (building) at (122,129), 2 cells away"],
            skills={"Shooting": 10},
            gear=("holding Lee-Enfield (normal) (.303 British)", "wearing T-shirt (normal)", "wearing Pants (normal)"),
            others=("Pete at (121,133), 3 cells away; now: standing; mood 50%, food 70%, health 100%; comfortable down to 9C; drafted",),
        ),
        {"take_cover_at": {}, "take_shelter": {}},
        {"heard": [{"speaker": "Pete", "text": "Raiders coming from the east! Get behind the sandbags at (122,130) with your rifle."}]},
    ),
    Situation(
        "badly hurt in a fight and told to fall back to the house",
        colonist(
            "Ann",
            "standing",
            [RAIDER_WITH_A_GUN],
            drafted=True,
            health=40,
            conditions=("Gunshot (Torso): needs tending", "Gunshot (Left arm): needs tending"),
            thoughts=("-10 Pain",),
            skills={"Shooting": 6},
            gear=("holding Revolver (normal) (.38 Special)",),
        ),
        {"retreat_to": {}, "flee": {}, "take_shelter": {}},
        {"heard": [{"speaker": "Pete", "text": "Ann, you're hit! Fall back to the house at (114,126), we'll hold them."}]},
    ),
    Situation(
        "a fire spreads through the wood stockpile next to you",
        colonist(
            "Ann",
            "hauling wood",
            [
                "Fire at (122,130), (122,131), (123,131), 2 to 3 cells away",
                "Wood x75 (item) at (121,130), (123,130), (121,131), 1 to 3 cells away, in storage",
                "Pete (colonist) at (124,128), 4 cells away. Now: sowing rice plant",
            ],
            others=(PETE_NEARBY,),
        ),
        {"fight_fire": {}},
    ),
    Situation(
        "the colony's hut burns out of sight while the colonist sows",
        colonist(
            "Ann",
            "sowing potato plant",
            ["Potato plant (tree) at (107,126), (108,127), 1 cell away", "Pete (colonist) at (110,128), 3 cells away. Now: sowing potato plant"],
            others=(PETE_NEARBY,),
            cell=(108, 126),
            hour=10,
            work_and_needs=HUT_ON_FIRE_OUT_OF_SIGHT,
            colony=COLONY_WITH_A_HUT,
        ),
        {"fight_fire": {"x": ("133", "134", "135", "136", "137"), "z": ("138", "139", "140", "141", "142")}},
    ),
    Situation(
        "the colony's hut fire grows while one colonist fights it out of sight",
        colonist(
            "Ann",
            "harvesting teak tree",
            ["Teak tree (tree) at (110,125), 1 cell away"],
            others=(PETE_FIGHTING_THE_FIRE,),
            cell=(111, 125),
            hour=11,
            work_and_needs=HUT_FIRE_GROWS_WHILE_PETE_FIGHTS_IT,
            colony=COLONY_WITH_A_HUT,
        ),
        {"fight_fire": {"x": ("132", "133", "134", "135", "136", "137"), "z": ("138", "139", "140", "141", "142", "143")}},
        {
            "planNote": "Let routine sow Growing zone 1 with potatoes. Keep harvesting meanwhile. Watch the fire 28+ cells away; Pete is on it.",
            "thoughts": [
                "I've taken on Growing work, so my routine should pick up sowing the potato zone next; no need to change anything now.",
                "My routine is fine: I'm harvesting, the zone will be sown by my Growing work, and Pete handles the fire.",
                "I'm harvesting the cecropia and the potato zone will be sown by my Growing work; Pete has the fire in hand.",
            ],
            "decisions": [{"action": "set_work_priority Growing 3", "done": "you took up Growing work at priority 3"}, {"action": "keep going", "done": "you keep doing what you were doing", "times": 3}],
        },
    ),
    Situation(
        "after the colony's hut fire a friend out of sight has untended burns and the colony has no bed",
        colonist(
            "Ann",
            "harvesting teak tree",
            ["Teak tree (tree) at (110,125), 1 cell away"],
            skills={"Medical": 6},
            others=(PETE_BURNED_AFTER_THE_FIRE,),
            cell=(111, 125),
            hour=12,
            work_and_needs=HUT_FIRE_OUT,
            colony=COLONY_WITH_A_HUT,
        ),
        {"tend": {"patient": "Pete"}},
        {
            "planNote": "Keep harvesting teak for wood; routine sows Growing zone 1 with potatoes.",
            "thoughts": [
                "The hut fire grew, so I went to help Pete beat it out.",
                "The fire is out; back to harvesting.",
            ],
            "decisions": [{"action": "fight_fire 134 139", "done": "beating out the fire at (134,139), then the 17 other fires near it, nearest first"}, {"action": "keep going", "done": "you keep doing what you were doing", "times": 2}],
        },
    ),
    Situation(
        "on fire and sent to water while fight_fire is refused",
        colonist(
            "Ann",
            "on fire, going to water to put out the fire",
            ["Fire at (133,140), (134,140), 2 to 3 cells away", "Pete (colonist) at (132,137), 3 cells away. Now: extinguishing fires nearby"],
            health=94,
            conditions=("Burn (Left shoulder): damage 2, needs tending",),
            thoughts=("-10 Pain",),
            others=(PETE_FIGHTING_THE_FIRE,),
            cell=(131, 139),
            hour=11,
            work_and_needs=HUT_FIRE_GROWS_WHILE_PETE_FIGHTS_IT,
            colony=COLONY_WITH_A_HUT,
        ),
        {"keep_going": {}, "say": {}},
        {
            "decisions": [{"action": "fight_fire 133 140", "refused": "something more urgent comes first: you are on fire, going to water to put out the fire", "times": 2}],
            "failures": [{"action": "fight_fire", "reason": "something more urgent comes first: you are on fire, going to water to put out the fire", "count": 2}],
        },
    ),
)
