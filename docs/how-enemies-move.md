# How enemies and animals move and pick targets

Reference for the agent that plays RimWorld 1.6 through `rw map` and `rw path`. It covers how raiders, animals, and broken colonists choose routes and targets.

Sources, in order of trust:

- `(code)` is the decompiled game, `Assembly-CSharp.dll` of the installed build. Citations name `Type.Method`.
- `(xml)` is a def file under `RimWorldMac.app/Data/Core/Defs/`. Citations give the path below that folder and the `defName`.
- `(wiki)` is https://rimworldwiki.com, read on 2026-12-02. `(wiki, not checked in code)` marks a claim the code did not confirm.

This save runs Core and Royalty only (`ModsConfig.xml` `activeMods`). Ideology, Biotech, Anomaly, and Odyssey rules are left out.

Time units: 60 ticks is one second at speed 1, 2,500 ticks is one game hour, and 60,000 ticks is one game day (code `GenDate.TicksPerHour`, `GenDate.TicksPerDay`).

## Read `lordJob` and `lordToil` on the map

> Look up the pawn's `lordToil` in this table to know what the group does next.

A lord is the game's group brain. Every raid, siege, pack, or escape group has one. The lord job is the plan. The lord toil is the current step of the plan, and it hands each pawn a duty (code `LordToil.UpdateAllDuties`).

| `lordJob` | `lordToil` | What the group does |
|---|---|---|
| `LordJob_AssaultColony` | `LordToil_AssaultColony` | Fights, trashes buildings, then digs. See "How raiders pick a target". (code `LordToil_AssaultColony.UpdateAllDuties`) |
| `LordJob_AssaultColony` | `LordToil_AssaultColonySappers` | Miners dig toward one bed. The rest escort them 15 to 19 cells away (ranged) or 23 to 26 cells away (melee). (code `LordToil_AssaultColonySappers.UpdateAllDuties`) |
| `LordJob_AssaultColony` | `LordToil_AssaultColonyBreaching` | Breachers cut a planned lane through walls toward one bed. Others escort. (code `LordToil_AssaultColonyBreaching.UpdateAllDuties`) |
| `LordJob_StageThenAttack` | `LordToil_Stage` | Waits within 28 cells of a staging spot. (code `LordToil_Stage.UpdateAllDuties`) |
| `LordJob_Siege` | `LordToil_Travel`, then `LordToil_Siege` | Walks to the siege spot, then builds cover and mortars within 14 to 25 cells of it. (code `LordJob_Siege.CreateGraph`, `LordToil_Siege`) |
| any raid | `LordToil_KidnapCover` | Carries a downed colonist off the map. (code `LordJob_Kidnap.CreateGraph`) |
| any raid | `LordToil_StealCover` | Carries items off the map. (code `LordJob_Steal.CreateGraph`) |
| any raid | `LordToil_PanicFlee` | Runs for the map edge after losses. (code `Lord.SetJob`) |
| any raid | `LordToil_ExitMap` | Leaves: gave up, satisfied, or no longer hostile. (code `LordJob_AssaultColony.CreateGraph`) |
| `LordJob_PrisonBreak` | `LordToil_Travel`, `LordToil_PrisonerEscape`, `LordToil_ExitMap` | Groups up, then runs for the edge. (code `LordJob_PrisonBreak.CreateGraph`) |
| `LordJob_MechanoidsDefend` | `LordToil_DefendPoint`, then `LordToil_AssaultColony` | A mech cluster guards its spot until provoked. (code `LordJob_MechanoidsDefend.CreateGraph`) |
| `LordJob_DefendAndExpandHive` | `LordToil_DefendAndExpandHive`, `LordToil_DefendHiveAggressively` | Insects stay near the hive, then fight farther out when hurt. (code `LordJob_DefendAndExpandHive.CreateGraph`) |

## Raid strategies and how one is chosen

> At low points expect a plain rush. From 700 points expect sappers or breachers to ignore your door and come through a wall.

The game draws a strategy at random, weighted by the raid's points. A strategy is skipped when its weight at those points is 0, when the faction may not use it, or when none of its arrival modes fits the faction (code `IncidentWorker_RaidEnemy.ResolveRaidStrategy`, `RaidStrategyWorker.CanUseWith`).

| Strategy `defName` | Weight by points | Other limits | `lordJob` and `lordToil` | Behaviour |
|---|---|---|---|---|
| `ImmediateAttack` | 1 at any points | Mechanoids weight 0 | `LordJob_AssaultColony`, `LordToil_AssaultColony` | Rush. Knows none of your traps. |
| `ImmediateAttackSmart` | 0 at 0, 0.5 at 1,000 | Faction needs `canUseAvoidGrid` (not mechanoids, not insects) | same, with avoid grid on | Paths around turret fire lines. Knows 30% of traps. |
| `StageThenAttack` | 1 at any points | Faction needs `canStageAttacks` (outlanders, tribes, pirates, mechanoids) | `LordJob_StageThenAttack`, `LordToil_Stage`, then `LordToil_AssaultColony` | Waits 5,000 to 15,000 ticks (2 to 6 hours), then rushes. Attacks early once 30% of the group is lost. |
| `ImmediateAttackSappers` | 0 at 700, 0.4 at 1,000 | Needs a pawn kind with `canBeSapper`. At least 2 pawns. | `LordJob_AssaultColony`, `LordToil_AssaultColonySappers` | Digs toward a bed. Avoid grid on. Knows 30% of traps. |
| `ImmediateAttackBreaching` | 0 at 700, 0.6 at 2,000 (mechanoids 0.25 at 1,000) | Edge walk-in only. Needs 1 good breacher at 200 points, 3 at 1,000, 4 at 4,000. | `LordJob_AssaultColony`, `LordToil_AssaultColonyBreaching` | Breaks a lane through walls. Knows no traps. |
| `ImmediateAttackBreachingSmart` | same curve as above, drawn separately | same | same, avoid grid on | Same lane, avoids turret lines, knows 30% of traps. |
| `Siege` | 0 at 500, 1.6 at 1,000 | Faction needs `canSiege` (outlanders, pirates). At least 4 pawns. Edge walk-in or edge drop. | `LordJob_Siege` | Builds cover and mortars, then assaults. |

Sources: weights and limits (xml `Storyteller/RaidStrategies_Basic.xml`, `RaidStrategies_Sapper.xml`, `RaidStrategies_Breach.xml`, `RaidStrategies_Siege.xml`; `FactionDefs/Factions_Misc.xml` and `Factions_Hidden.xml` flags `canSiege`, `canStageAttacks`, `canUseAvoidGrid`). Lord settings per strategy (code `RaidStrategyWorker_*.MakeLordJob`). Stage wait and early start (code `LordJob_StageThenAttack` constructor and `CreateGraph`). Breacher count (code `RaidStrategyWorker_ImmediateAttackBreaching.MinGoodBreachersFromPointCurve`). Trap knowledge (code `LordJob_AssaultColony.AvoidTrapRatio`).

Mechanoids have weight 0 for `ImmediateAttack` and cannot use the smart variant, so a mech raid stages first or breaches (xml `RaidStrategies_Basic.xml` `ImmediateAttack`, `StageThenAttack`; `Factions_Hidden.xml` `Mechanoid`). On a map with a river or coast, mechs from 500 points can also use `EmergeFromWater` (weight 0.25 at 1,000), a rush that starts in the water (xml `RaidStrategies_Basic.xml` `EmergeFromWater`; code `PawnsArrivalModeWorker_EmergeFromWater.CanUseWith`).

A siege assaults when its builders or its mortars are gone, on an 8% roll each time a sieger is hurt, after 30% losses, or after 1.5 to 3 days (code `LordJob_Siege.CreateGraph`). The siege builds 2 to 4 short lines of sandbags or barricades, and one mortar per 60 of its blueprint points, at most 2 (code `SiegeBlueprintPlacer`).

## Arrival modes

> When drop pods are possible, keep colonists under thick roof or in rooms with turrets, because center drops land in the middle of the base.

The strategy lists the arrival modes it allows. The game then draws one, weighted by points (code `IncidentWorker_Raid.TryResolveRaidArriveMode`; xml `Misc/PawnsArrivalModeDefs/PawnsArrivalModes.xml`).

| Arrival `defName` | Weight by points | Tech needed | Where they appear |
|---|---|---|---|
| `EdgeWalkIn` | 1.0 at 300, 0.4 at 700 | none | One edge spot (code `PawnsArrivalModeWorker_EdgeWalkIn.TryResolveRaidSpawnCenter`) |
| `EdgeWalkInGroups` | 0 at 100, 0.3 at 300, 0.5 at 700 | none | Several groups at different edge spots (code `PawnsArrivalModeWorkerUtility.SplitIntoRandomGroupsNearMapEdge`) |
| `EdgeDrop` | 0 at 300, 0.3 at 700 | Industrial | Pods far from the colony (code `DropCellFinder.FindRaidDropCenterDistant`) |
| `EdgeDropGroups` | 0 at 100, 0.2 at 300, 0.5 at 700 | Industrial | Pod groups near edges |
| `CenterDrop` | 0 at 300, 3.5 at 1,000 | Industrial | Pods near the colony center. Non-mech hostiles may punch through roofs. Pods open after 520 ticks. (code `PawnsArrivalModeWorker_CenterDrop.TryResolveRaidSpawnCenter`) |
| `RandomDrop` | 0 at 300, 1.9 at 1,000 | Industrial | Each raider in its own pod at a random spot (code `PawnsArrivalModeWorker_RandomDrop.Arrive`) |

Tribes are Neolithic, so they never drop (code `PawnsArrivalModeWorker.CanUseWith`; xml `FactionDefs/Factions_Misc.xml` `TribeBase` `techLevel`). Siege raids walk in or edge drop. Sapper and stage raids never center drop or random drop (xml strategy `arriveModes`).

## How raiders pick a target

> Expect raiders who see no colonist within 65 cells to walk to a random colony building first. Bait them with a cheap building in your kill zone.

The `AssaultColony` duty tries these job givers in order and takes the first that returns a job (xml `DutyDefs/Duties_Misc.xml` `AssaultColony`):

1. Fight an enemy within 65 cells (keep the target up to 72 cells) (`JobGiver_AIFightEnemies`).
2. Trash a building within 5 cells that it can see (`JobGiver_AITrashColonyClose`).
3. Trash a random reachable colony building anywhere on the map (`JobGiver_AITrashBuildingsDistant`).
4. Walk to the nearest reachable hostile anywhere (`JobGiver_AIGotoNearestHostile`).
5. Trash any reachable colony building, walls and doors included (`JobGiver_AITrashBuildingsDistant` with `attackAllInert`).
6. Dig through whatever blocks the path to a player target within 50 cells (`JobGiver_AISapper` with `canMineNonMineables` off).

Walls, doors, fences, columns, sandbags, and barricades are "inert" (xml `ThingDefs_Buildings/Buildings_Structure.xml` `DoorBase`, `Wall`, `Fence`, `Column`; `Buildings_Security.xml` `Sandbags`, `Barricade`). Steps 2 and 3 skip inert buildings except on a 0.8% roll per building, per raider, per 3-hour block (code `TrashUtility.ShouldTrashBuilding`). Raiders never trash traps (code `TrashUtility.ShouldTrashBuilding`).

When a raider shoots, it picks among targets by score, weighted at random. The score starts at 60 and loses 1 per cell of distance, up to 40. A target that aims at the shooter gets +10. The shooter's last target gets +40 for 300 ticks. The target's cover subtracts 10 times its block chance. A downed pawn gets -50 (code `AttackTargetFinder.GetShootingTargetScore`).

## When raiders leave

> Down or kill 40% to 70% of a human raid and the rest flee. Count downed and captured raiders toward that.

- Panic flee: a human faction's lord flees once violent losses reach a fraction of everyone who ever joined it. The fraction is drawn once per lord from 0.4 to 0.7 (code `Lord.SetJob`, `Trigger_FractionPawnsLost.ActivateOn`, `FactionDef.attackersDownPercentageRangeForAutoFlee`). Downed, killed, and captured pawns count as violent losses (code `Lord.Notify_PawnLost`).
- Mechanoids and insects never flee (xml `FactionDefs/Factions_Hidden.xml` `Mechanoid`, `Insect` `autoFlee` false).
- Give up: human raiders leave after 26,000 to 38,000 ticks (10 to 15 hours) of assault, or 33,000 to 38,000 ticks for sappers and breachers (code `LordJob_AssaultColony.AssaultTimeBeforeGiveUp`, `SapTimeBeforeGiveUp`, `BreachTimeBeforeGiveUp`).
- Satisfied: human raiders leave once the colony takes damage above 25% to 35% of its starting health total, and at least 900 damage (code `LordJob_AssaultColony.CreateGraph`, `Trigger_FractionColonyDamageTaken`).

## Kidnapping, stealing, and burning

> Pull downed colonists out of a raid fast. A raider within 8 cells of a downed colonist will carry them off.

- Kidnap: the lord switches to kidnapping when one raider is within 8 cells of a downed humanlike colonist, can reach the map edge, can use its hands, and no raider was hurt in the last 300 ticks (code `Trigger_KidnapVictimPresent.ActivateOn`, `KidnapAIUtility.TryFindGoodKidnapVictim`).
- Steal: the lord switches to stealing when items within 7 cells of the raiders are worth more than the group's combat power times 2 to 10. Each counted item stack is worth at least 320 silver. No raider may have been hurt in the last 300 ticks (code `Trigger_HighValueThingsAround.ActivateOn`, `StealAIUtility.StartStealingMarketValueThreshold`, `StealAIUtility.TryFindBestItemToSteal`).
- Burn: a humanlike trashing a flammable building sets it on fire 35% of the time, but never a door (code `TrashUtility.TrashJob`). Raiders ignite sown crops (not trees) within 5 cells unless it rains harder than 0.25 on unroofed crops (code `JobGiver_AITrashColonyClose`, `TrashUtility.ShouldTrashPlant`).

## Doors, walls, sappers, and breachers

> Treat a closed door as a wall for ordinary raiders. Check `rw path -mode walls` from the raid's side to see where sappers will dig.

`TraverseMode` is the rule set a path search uses for doors and walls. `rw path` exposes three of them:

| `rw path` mode | `TraverseMode` | Closed door you own | Wall |
|---|---|---|---|
| `normal` | `NoPassClosedDoors` | Impassable unless held open (code `PathUtility.GetDoorCost`) | Impassable |
| `doors` | `PassDoors` | +150, or open time if the pawn can open it (code `PathUtility.GetDoorCost`) | Impassable |
| `walls` | `PassAllDestroyableThings` | +50 + 0.2 × HP (code `PathUtility.GetDoorCost`) | +70 + 0.2 × HP (code `PathGridJob.CostForCell`, `PathFinderCostTuning.DefaultTuning`) |

- Hostile pawns cannot open your doors (code `Building_Door.PawnCanOpen`, `GenAI.MachinesLike`). An ordinary raider walks with `TraverseMode.ByPawn` and no door bashing, so your closed doors block it like walls. Read its route with `rw path -mode normal` (code `JobGiver_AIFightEnemy.FindAttackTarget` passes `canBashDoors: false`).
- Ordinary raiders hit doors and walls only at steps 5 and 6 of the target list, when no hostile is reachable (code order in xml `Duties_Misc.xml` `AssaultColony`).
- A 300 HP wall costs 130 in `walls` mode. One normal step costs about 13 ticks for a human, so a sapper breaks the wall when the way around adds about 10 or more cells (code `PathFinderCostTuning`, `PathFinderJob.Execute`). This is inferred from the costs.
- Sappers: the sapper target is a random owned colonist bed reachable through destroyable things. With no such bed it is a cell next to a random colony building, then a random colonist (code `GenAI.RandomRaidDest`). Each sapper paths with `PassAllDestroyableThings` and mines or attacks the first blocking building on the path (code `JobGiver_AISapper.TryGiveJob`, `DigUtility.PassBlockerJob`). A good sapper has a building-destroying weapon and Mining 4 or more (code `SappersUtility.IsGoodSapper`). Sappers fight only enemies within 12 cells, and need line of sight for non-pawn targets (xml `DutyDefs/Duties_Misc.xml` `Sapper`).
- Breachers: they also aim at `GenAI.RandomRaidDest`, but plan one lane before they start (code `LordToil_AssaultColonyBreaching.UpdateAllDuties`). The lane uses cheaper walls (20 + 0.015 × HP), +20 for natural rock, +30 in random noise patches, and +600 in fogged rooms that hold sleeping pawns, hives, or cryptosleep caskets (code `BreachingGrid.CreateBreachPath`, `BreachingGrid.DangerousRoomCost`). So breachers go through walls far more readily than `rw path -mode walls` suggests. The lane is 1 cell wide for small raids and 2 for 120 raiders (code `LordToil_AssaultColonyBreaching.BreachRadiusFromNumRaiders`).

## Traps

> Put traps where ordinary and plain breacher raids walk. Smart, sapper, and smart breacher raids know a fixed 30% of your traps and route around those.

Who knows a trap (code `Building_Trap.KnowsOfTrap`):

- Pawns of any faction not hostile to the trap's owner (your colonists, visitors, traders).
- Wild animals that are not in an aggressive mental state. Manhunters do not know traps.
- Factionless humanlikes (wild men), released prisoners, and your guests.
- Raiders whose lord uses `AvoidTrapRatio`. Only `LordJob_AssaultColony` with the smart avoid grid sets it, at 0.3 (code `LordJob_AssaultColony.AvoidTrapRatio`). Which traps are known is fixed per faction and trap, so the same 30% stays known for that faction (code `Building_Trap.KnowsOfTrap` seeds `Rand.ValueAsync` with faction and trap ids).

Nothing in the code teaches raiders a trap after they see it fire. Trap knowledge depends only on the rules above (code `Building_Trap.KnowsOfTrap`).

Spring chance when a pawn steps on the trap (code `Building_Trap.SpringChance`):

| Pawn | Chance |
|---|---|
| Does not know the trap | 100% |
| Knows it, another faction | 0% |
| Knows it, same faction as the trap (your colonists) | 0.5% |
| Knows it, wild animal | 20% × the trap's `trapPeacefulWildAnimalsSpringChanceFactor` |
| Knows it, factionless humanlike | 30% |

The result is multiplied by the trap's `TrapSpringChance` stat and the pawn's `PawnTrapSpringChance` stat (code `Building_Trap.SpringChance`). Pawn kinds with `immuneToTraps` never spring traps (code `Building_Trap.SpringChance`).

- A pawn that knows a trap sees +800 path cost on its cell and loses 40 ticks walking onto it (code `Building_Trap.PathFindCostFor`, `Building_Trap.PathWalkCostFor`). It re-plans when a known trap lies within the next 20 cells of its path (code `Pawn_PathFollower`, `PawnUtility.KnownDangerAt`).
- A spike trap strikes 5 times. Each hit deals `TrapMeleeDamage` × 0.8 to 1.2 as Stab damage, with armor penetration 1.5% of the damage (code `Building_TrapDamager.SpringSub`). The listed `TrapMeleeDamage` is already divided by 5 (code `StatWorker_MeleeDamageAmountTrap.GetValueUnfinalized`). The spike trap's base is 100, scaled by the stuff's sharp damage factor (xml `ThingDefs_Buildings/Buildings_Security.xml` `TrapSpike`).
- Spike traps are destroyed when they spring (xml `TrapSpike` `trapDestroyOnSpring`). Auto rearm places a new blueprint when the trap sits in the home area and its research is done (code `Building_Trap.CheckAutoRebuild`, `Building_Trap.SpawnSetup`).
- Spike traps cannot sit next to another trap (xml `TrapSpike` `PlaceWorker_NeverAdjacentTrap`).

## Path costs

> Raiders are never drafted, so to them each shallow water cell costs 210. A strip of shallow water or marsh turns a raid aside better than any wall you can afford early.

Path cost is the extra ticks a pawn spends to enter a cell, on top of its own ticks per step. A cell with cost 10,000 or more is impassable (code `PathGrid.ImpassableCost`).

The base cost of a cell is the largest of the terrain cost, each thing's `pathCost`, and the snow cost. It is not their sum (code `PathGrid.CalculatedCostAt`). The path search adds the extras listed below, and each step adds the pawn's own move ticks (code `PathGridJob.CostForCell`, `PathFinderJob.Execute`).

| Cell content | Cost | Source |
|---|---|---|
| Smooth stone, built floors | 0 | code `TerrainDefGenerator_Stone.ImpliedTerrainDefs`; xml `TerrainDefs/Terrain_Floors.xml` |
| Rough-hewn stone, packed dirt, straw matting | 1 | code `TerrainDefGenerator_Stone`; xml `Terrain_Road.xml` `PackedDirt`, `Terrain_Floors.xml` `StrawMatting` |
| Rough stone, soil, rich soil, gravel | 2 | code `TerrainDefGenerator_Stone`; xml `Terrain_Natural.xml` `Soil`, `SoilRich`, `Gravel` |
| Mossy soil | 3 | xml `Terrain_Natural.xml` `MossyTerrain` |
| Sand, riverbank | 4 | xml `Terrain_Natural.xml` `Sand`, `Riverbank` |
| Mud, marshy soil, soft sand, ice | 14 | xml `Terrain_Natural.xml` `Mud`, `MarshyTerrain`, `SoftSand`, `Ice` |
| Shallow water, marsh | 30, plus 180 when planning if undrafted (18 if drafted) | xml `Terrain_Water.xml` `WaterShallowBase`, `Marsh`, `WaterBase` `extraNonDraftedPerceivedPathCost`; code `PerceptualSource` |
| Chest-deep water | 42, plus the same 180 or 18 | xml `Terrain_Water.xml` `WaterChestDeepBase` |
| Deep water | impassable | xml `Terrain_Water.xml` `WaterDeepBase` |
| Snow: thin, medium, thick | 4, 8, 12 (from depth 0.25, 0.5, 0.75) | code `WeatherBuildupUtility.MovementTicksAddOn`, `GetCategory` |
| Crops, tall grass | 14 | xml `Plants_Cultivated_Farm.xml`, `Plants_Wild_General.xml` `Plant_TallGrass` |
| Bushes, dining chair | 30 | xml `Plants_Bases.xml` `BushBase`; `Buildings_Furniture.xml` `DiningChair` |
| Trees, sandbags, barricade, rock chunks, tables, beds, campfire | 42 | xml `Plants_Bases.xml` `TreeBase`; `Buildings_Security.xml`; `Various_Stone.xml` `ChunkBase`; `Buildings_Furniture.xml`; `Buildings_Temperature.xml` `Campfire` |
| Turrets | 50 | xml `Buildings_Security_Turrets.xml` |
| Fence | 80, impassable to fence-blocked animals | xml `Buildings_Structure.xml` `Fence`; code `PathGrid.CalculatedCostAt` |
| Wall, natural rock | impassable except in `walls` mode | xml `Buildings_Structure.xml` `Wall`, `Buildings_Natural.xml` `RockBase` |

Extras the path search adds (code `PathGridJob.CostForCell`, `PathGrid.CalculatedCostAt`, `PathFinderJob.IndexCost`):

- Fire: +1,000 for a burning cell and +150 for each burning neighbour. This applies to route planning only.
- Moving from one closed door straight into another: +45.
- A cell another pawn blocks: +175, checked only within 32 cells of the start or goal.
- Smart raiders (avoid grid on): +360 for each turret that can see the cell within its range plus 4, capped at 2,040 (code `AvoidGrid.PrintAvoidGridAroundTurret`, `AvoidGridTuning.PathCostFactor`).
- Known trap: +800 (see "Traps").
- Outside the lord's walk area: +70.

How the cost becomes movement:

- Walking time per cell is the pawn's move ticks plus the cell cost plus the trap walk cost, capped at 450 ticks (code `Pawn_PathFollower.CostToMoveIntoCell`).
- Walking along a row of sandbags, barricades, or chunks charges the 42 only once. Trees, bushes, and crops charge every cell (code `PathGrid.IsPathCostIgnoreRepeater`; xml `pathCostIgnoreRepeat` false in `Plants_Bases.xml`).
- Diagonal steps are blocked when either side cell is impassable or holds a full-height building such as a wall or a door. So no pawn cuts a corner past a doorframe (code `PathFinderJob.Execute`, `BuildingSource.SetBuildingData`).
- Colonists search for the cheapest route. Animals use heuristic strength 1.75. Other AI pawns use 1 up to 40 cells and 2 at 120 cells, which makes long raider routes greedier than `rw path` shows (code `PathFinder.DetermineHeuristicStrength`).

## Cover and where shooters stand

> Put sandbags on the cardinal side facing the enemy, with the shooter directly behind. Keep enemies at least 3 cells from your cover, because point-blank fire ignores most of it.

- Only the 8 cells around the target give cover. Each one blocks with its base chance: 75% for full-height things (walls, closed doors, rock), otherwise its `fillPercent` (code `CoverUtility.CalculateOverallBlockChance`, `CoverUtility.BaseBlockChance`). An open door gives 0 (code `CoverUtility.BaseBlockChance`).
- Base values: sandbags and barricades 55%, rock chunks 50%, turrets 50%, tables and beds 40%, dining chair 35%, trees 25%, fence and column 25%, bushes 20% (xml `fillPercent` in `Buildings_Security.xml`, `Various_Stone.xml` `ChunkBase`, `Buildings_Security_Turrets.xml`, `Buildings_Furniture.xml`, `Plants_Bases.xml`, `Buildings_Structure.xml`).
- The angle between the cover cell and the shot direction scales the chance: under 15° ×1, under 27° ×0.8, under 40° ×0.6, under 52° ×0.4, under 65° ×0.2, else 0. The angle to a diagonal cover cell counts 1.75 times (code `CoverUtility.TryFindAdjustedCoverInCell`).
- A shooter within 1.9 cells of the cover cell gets ×0.33, and within 2.9 cells ×0.67 (code `CoverUtility.TryFindAdjustedCoverInCell`).
- Several cover cells combine as 1 - (1 - a)(1 - b) (code `CoverUtility.CalculateOverallBlockChance`).
- A ranged AI pawn stays put if it already has any cover and can hit its target, or if it is within 5 cells and can hit (code `JobGiver_AIFightEnemy.TryGiveJob`). Otherwise it picks a firing cell by score. Cover from the target adds 0.55 × block chance. The score drops 3.3% per cell of distance from the shooter and favours about 80% of the weapon's range. It halves within 5 cells of the target, and is ×0.4 on cells with sandbags or other pass-through things. It never picks a burning cell (code `CastPositionFinder.CastPositionPreference`, `JobGiver_AIFightEnemies.TryFindShootingPosition`). Smart raiders also avoid cells in turret fire lines (code `CastPositionFinder`, avoid grid factor).

## Animals

> Hunt from range with a stealthy hunter. Close shots triple the revenge chance, and half the time the whole herd within 24 cells joins.

- Revenge: a wild animal hit by a pawn of a humanlike faction, or by a turret, turns manhunter on a roll. The chance is the race's `manhunterOnDamageChance` × the difficulty factor, +50% with scaria. It is ×3 at 1 cell falling to ×1 at 30 cells, and ×(1 - the attacker's hunting stealth) (code `Pawn_MindState.Notify_DamageTaken`, `PawnUtility.GetManhunterOnDamageChance`). Core races use 10%, 50%, or 100% (xml `ThingDefs_Races` `manhunterOnDamageChance`).
- On revenge, 50% of the time every packmate within 24 cells also turns manhunter (code `Pawn_MindState.StartManhunterBecauseOfPawnAction`). A failed tame rolls `manhunterOnTameFailChance` the same way (code `Pawn_MindState.CheckStartMentalStateBecauseRecruitAttempted`).
- Manhunter is temporary: at least 10,000 ticks, then ends with mean time 0.3 days (xml `MentalStateDefs/MentalStates_Mood.xml` `BaseMentalState`, `MentalStates_Special.xml` `Manhunter`). An animal with scaria gets the permanent state, which does not end on sleep or downing (code `PawnUtility.ManhunterStateFor`; xml `ManhunterPermanent`).
- Manhunter packs get the permanent state and scaria, and leave the map 60,000 to 120,000 ticks (1 to 2 days) after arrival (code `IncidentWorker_AggressiveAnimals.TryExecuteWorker`).
- Manhunters attack humanlikes and mechanoids, not other animals (code `MentalState_Manhunter.ForceHostileTo`, `JobGiver_Manhunter.FindPawnTarget`). With no reachable target, they find the last cell before the closed door on the path to the target and wander within 9 regions of it (code `JobGiver_Manhunter.TryGiveJob`). They hit a door only when the target they chase goes through it (code `JobGiver_Manhunter.MeleeAttackJob` sets `attackDoorIfTargetLost`). Read their gathering spot with `rw path -mode doors`. Manhunters also attack turrets in sight within 70 cells (code `JobGiver_Manhunter.FindTurretTarget`).
- Predators hunt only when they find no other food (code `FoodUtility.TryFindBestFoodSourceFor`). Valid prey fits `maxPreyBodySize` and, unless downed, has combat power × health × body size below the predator's (code `FoodUtility.IsAcceptablePreyFor`). The predator picks the best score. A human scores as if 35 cells farther away, and a downed pawn scores as weak (code `FoodUtility.GetPreyScoreFor`). A predator under 25% health hunts only downed prey (code `FoodUtility.BestPawnToHuntForPredator`).
- Wild animals flee from danger within 18 cells and run 24 cells. They also flee 60 or more fires within 10 cells (code `JobGiver_AnimalFlee`). Calm wild animals know your traps (see "Traps").

## Broken colonists and prison breaks

> Lock a berserk colonist out of the base rather than fight it. Keep prisoners in rooms with one door.

- Berserk: half the time it waits 90 ticks. Otherwise it melee-attacks the best non-downed pawn within 40 cells, bashes doors, and treats everyone as hostile (code `JobGiver_Berserk.TryGiveJob`, `MentalState_Berserk.ForceHostileTo`). It lasts 40,000 to 60,000 ticks with mean time 0.166 days in between, and ends on sleep (xml `MentalStates_Special.xml` `Berserk`).
- Murderous rage hunts one chosen target and bashes doors to reach it. It lasts 100,000 ticks (code `MentalState_MurderousRage`, `JobGiver_MurderousRage`; xml `MentalStates_Mood.xml` `MurderousRage`).
- Psychotic wandering (`Wander_Psychotic`) lasts 70,000 to 90,000 ticks. Sad wandering (`Wander_Sad`) and fire-starting spree are shorter (xml `MentalStates_Mood.xml`). A jailbreaker walks to a prisoner and starts a prison break, and lasts 60,000 ticks (code `MentalState_Jailbreaker.Notify_InducedPrisonerToEscape`; xml `Jailbreaker`).
- Prison break mean time: 60 days per awake prisoner in a prison cell (`PawnKindDef.basePrisonBreakMtbDays`). It is divided by the prisoner's moving capacity and by the number of doors that lead out of the cell. A recent escape multiplies it by up to 20 (code `PrisonBreakUtility.InitiatePrisonBreakMtbDays`).
- When a break starts, every prison room within 20 cells joins, each other room with 50% chance. Half the time the starter becomes a sapper who digs (code `PrisonBreakUtility` `DistanceToJoinPrisonBreak`, `ChanceForRoomToJoinPrisonBreak`, `StartPrisonBreak`).
- Escapees can open any door (code `LordJob_PrisonBreak.CanOpenAnyDoor`). They group up, then run for the edge and fight enemies within 14 cells (xml `DutyDefs` `PrisonerEscape`). When no edge is reachable they dig (code `LordJob_PrisonBreak.CreateGraph`).

## Mechanoid clusters and infestations

> Do not build or fight next to a dormant mech cluster until you are ready. Damage to it or building near it wakes it.

- A mech cluster's lord defends its spot. Harm from a faction triggers a 50% chance per hit, a lost mech triggers it always, and the group then attacks. It returns to defense after 1,380 ticks without harm. Once any cluster building drops below 50% health, or the cluster is defeated, the attack stays permanent (code `LordJob_MechanoidsDefend.CreateGraph`).
- Clusters need at least 400 raid points. They wake on direct damage, on building within 2 cells of a mech or of a non-wall building, by a proximity activator (12.9 cell radius), or by a countdown activator (wiki, not checked in code; https://rimworldwiki.com/wiki/Mechanoid_cluster).
- Infestations spawn under thick roof, at -17 °C or warmer, within 30 cells of a colony building (code `InfestationCellFinder`).
- Insects attack enemies within 10 cells of their hive. After a hit (50% chance), a death, or an attack on a hive, they fight out to 40 cells (code `LordJob_DefendAndExpandHive.CreateGraph`, `LordToil_DefendAndExpandHive`, `LordToil_DefendHiveAggressively`). Insects chasing a target attack the door it went through (code `JobGiver_HiveDefense.MeleeAttackJob`).
- Natural infestations come at most once every 20 days and not with 30 or more hives (wiki, not checked in code; https://rimworldwiki.com/wiki/Infestation).

## Wiki vs code mismatches

The code wins in each case.

1. Arrival odds. https://rimworldwiki.com/wiki/Raids gives fixed odds: walk-in 45%, edge groups 15%, drop pods 30%, scattered pods 10%. The code uses weights that change with points, so drops cannot happen under 300 points and center drops dominate around 1,000 points (xml `PawnsArrivalModes.xml`; code `IncidentWorker_Raid.TryResolveRaidArriveMode`).
2. Smart raids and traps. The Raids page says smart raids "do not avoid traps like Spike Traps nor IEDs in any way" and smart breachers "do not actually notice any of your traps". The code gives smart, sapper, and smart breacher raids `AvoidTrapRatio` 0.3, so they know 30% of traps (code `LordJob_AssaultColony.AvoidTrapRatio`, `Building_Trap.KnowsOfTrap`). https://rimworldwiki.com/wiki/Traps agrees with the code.
3. Breachers have a target. The Events page served at https://rimworldwiki.com/wiki/Manhunter_pack says breachers "attack walls in their path indiscriminately, as opposed to sappers having a target". In the code, breachers aim at the same random owned bed as sappers and plan one breach lane to it (code `LordToil_AssaultColonyBreaching.UpdateAllDuties`, `GenAI.RandomRaidDest`).
4. Path cost repeats. https://rimworldwiki.com/wiki/Movement_speed says things with path cost 25 or more do not slow a pawn again on the next cell. In the code that holds only for defs with `pathCostIgnoreRepeat`. Trees, bushes, and other plants set it false, so they slow every cell (code `PathGrid.IsPathCostIgnoreRepeater`; xml `Plants_Bases.xml`). The page carries a fact-check tag.
5. Manhunter pack duration. The Events page gives "24-54 hours, or until destruction". The code sets the leave time 60,000 to 120,000 ticks after arrival, which is 24 to 48 hours (code `IncidentWorker_AggressiveAnimals.TryExecuteWorker`).
6. Predator prey size. The predator text served at https://rimworldwiki.com/wiki/Predator says predators hunt "almost any animal smaller than them". The code limits prey by `maxPreyBodySize` and by combat power × health × body size, so a predator can take prey of larger body size when it is weaker (code `FoodUtility.IsAcceptablePreyFor`).
7. Missing leave rule. The Raids page lists only the 40% to 70% loss rule and the 10 to 15 hour timeout. The code also sends human raiders home once colony damage passes 25% to 35% of its starting health total (code `LordJob_AssaultColony.CreateGraph`). The Events page mentions colony damage without numbers.

Wiki claims the code confirmed: trap spring chances, spike trap damage, cover values and angle bands, the 40% to 70% flee range, the 10 to 15 hour timeout, temporary manhunter duration (10,000 ticks, mean 18,000 more), berserk duration, infestation cell rules, and that tribes never drop.
