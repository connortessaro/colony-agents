using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class OrderProgressReader
    {
        public static HashSet<int> BlueprintIds(Map map)
        {
            return map.listerThings.ThingsInGroup(ThingRequestGroup.Blueprint).Select(thing => thing.thingIDNumber).ToHashSet();
        }

        public static BlueprintsTarget? NewBlueprints(Map map, HashSet<int> before)
        {
            List<PlacedBlueprint> placed = map.listerThings.ThingsInGroup(ThingRequestGroup.Blueprint)
                .OfType<Blueprint_Build>()
                .Where(blueprint => !before.Contains(blueprint.thingIDNumber))
                .Select(blueprint => new PlacedBlueprint(blueprint.def.entityDefToBuild.defName, blueprint.def.entityDefToBuild is TerrainDef, blueprint.Position.x, blueprint.Position.z))
                .ToList();
            return placed.Count == 0 ? null : new BlueprintsTarget(placed);
        }

        public static OrderReading Read(Map map, OrderTarget target)
        {
            switch (target)
            {
                case BlueprintsTarget blueprints: return ReadBlueprints(map, blueprints);
                case BillTarget bill: return ReadBill(map, bill);
                case StockpileTarget stockpile: return ReadStockpile(map, stockpile);
                case ResearchTarget research: return ReadResearch(map, research);
                default: return new OrderReading(new BlueprintProgress(0, 0, 0, 0), new StallCause[0]);
            }
        }

        private static OrderReading ReadBlueprints(Map map, BlueprintsTarget target)
        {
            int built = 0, frames = 0, waiting = 0, removed = 0;
            var unfinished = new List<Thing>();
            foreach (PlacedBlueprint placed in target.Placed)
            {
                BuildableDef? def = placed.IsFloor
                    ? DefDatabase<TerrainDef>.GetNamedSilentFail(placed.DefName)
                    : DefDatabase<ThingDef>.GetNamedSilentFail(placed.DefName);
                var cell = new IntVec3(placed.X, 0, placed.Z);
                if (def == null || !cell.InBounds(map))
                {
                    removed++;
                    continue;
                }
                List<Thing> here = map.thingGrid.ThingsListAtFast(cell);
                Thing? blueprint = here.FirstOrDefault(thing => thing is Blueprint_Build && thing.def.entityDefToBuild == def);
                Thing? frame = here.FirstOrDefault(thing => thing is Frame && thing.def.entityDefToBuild == def);
                if (blueprint != null)
                {
                    waiting++;
                    unfinished.Add(blueprint);
                }
                else if (frame != null)
                {
                    frames++;
                    unfinished.Add(frame);
                }
                else if (def is TerrainDef floor ? map.terrainGrid.TerrainAt(cell) == floor : here.Any(thing => thing.def == def))
                {
                    built++;
                }
                else
                {
                    removed++;
                }
            }
            var progress = new BlueprintProgress(built, frames, waiting, removed);
            return new OrderReading(progress, unfinished.Count == 0 ? new StallCause[0] : BuildCauses(map, unfinished));
        }

        private static List<StallCause> BuildCauses(Map map, List<Thing> unfinished)
        {
            var causes = new List<StallCause>();
            List<Pawn> builders = map.mapPawns.FreeColonistsSpawned.Where(pawn => !pawn.WorkTypeIsDisabled(WorkTypeDefOf.Construction)).ToList();
            AddWorkCause(causes, map, WorkTypeDefOf.Construction);
            var needed = new Dictionary<ThingDef, int>();
            foreach (Thing thing in unfinished)
            {
                if (thing is Blueprint_Build blueprint)
                {
                    foreach (ThingDefCountClass cost in blueprint.TotalMaterialCost())
                        needed[cost.thingDef] = needed.GetValueOrDefault(cost.thingDef) + cost.count;
                }
                else if (thing is Frame frame)
                {
                    foreach (ThingDefCountClass cost in frame.TotalMaterialCost())
                        needed[cost.thingDef] = needed.GetValueOrDefault(cost.thingDef) + frame.ThingCountNeeded(cost.thingDef);
                }
            }
            foreach (KeyValuePair<ThingDef, int> material in needed)
            {
                int onMap = Buildables.CountOnMap(map, material.Key);
                if (material.Value > onMap)
                    causes.Add(new MaterialShort(material.Key.label, material.Value, onMap));
            }
            Thing first = unfinished[0];
            if (builders.Count > 0 && !builders.Any(pawn => pawn.CanReach(first, PathEndMode.Touch, Danger.Deadly)))
                causes.Add(new CannotReach(first.def.entityDefToBuild.label, first.Position.x, first.Position.z));
            return causes;
        }

        private static OrderReading ReadBill(Map map, BillTarget target)
        {
            foreach (Building_WorkTable bench in map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>())
            {
                Bill_Production? bill = bench.BillStack.Bills.OfType<Bill_Production>().FirstOrDefault(each => each.GetUniqueLoadID() == target.BillId);
                if (bill == null)
                    continue;
                string product = bill.recipe.ProducedThingDef?.label ?? bill.recipe.label;
                var progress = new BillProgress(true, product, bill.recipe.WorkerCounter.CountProducts(bill), bill.targetCount);
                var causes = new List<StallCause>();
                WorkTypeDef? workType = Bills.WorkTypeFor(bench, bill.recipe);
                if (workType != null)
                    AddWorkCause(causes, map, workType);
                List<MissingIngredient> missing = Bills.MissingIngredients(map, bill.recipe);
                if (missing.Count > 0)
                    causes.Add(new IngredientsMissing(missing.Select(ingredient => ingredient.Summary).ToList()));
                List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned.ToList();
                if (colonists.Count > 0 && !colonists.Any(pawn => pawn.CanReach(bench, PathEndMode.InteractionCell, Danger.Deadly)))
                    causes.Add(new CannotReach(bench.def.label, bench.Position.x, bench.Position.z));
                if (bench.TryGetComp<CompPowerTrader>() is { PowerOn: false })
                    causes.Add(new NoPower(bench.def.label));
                return new OrderReading(progress, causes);
            }
            return new OrderReading(new BillProgress(false, "", 0, 0), new StallCause[0]);
        }

        private static OrderReading ReadStockpile(Map map, StockpileTarget target)
        {
            Zone_Stockpile? stockpile = map.zoneManager.AllZones.OfType<Zone_Stockpile>().FirstOrDefault(zone => zone.ID == target.ZoneId);
            if (stockpile == null)
                return new OrderReading(new StockpileProgress(false, 0, 0, 0), new StallCause[0]);
            ThingFilter filter = stockpile.settings.filter;
            List<Thing> accepted = stockpile.slotGroup.HeldThings.Where(filter.Allows).ToList();
            var progress = new StockpileProgress(true, stockpile.CellCount, accepted.Select(thing => thing.Position).Distinct().Count(), accepted.Count);
            var causes = new List<StallCause>();
            AddWorkCause(causes, map, WorkTypeDefOf.Hauling);
            List<Thing> waiting = map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver)
                .Where(thing => thing.Spawned && !thing.Position.Fogged(map) && filter.Allows(thing) && !thing.IsInAnyStorage())
                .ToList();
            int forbidden = waiting.Count(thing => thing.IsForbidden(Faction.OfPlayer));
            if (waiting.Count == forbidden)
                causes.Add(new NothingToStore(forbidden));
            return new OrderReading(progress, causes);
        }

        private static OrderReading ReadResearch(Map map, ResearchTarget target)
        {
            ResearchProjectDef? project = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(target.ProjectDefName);
            if (project == null)
                return new OrderReading(new ResearchProgress(false, false, 0), new StallCause[0]);
            var progress = new ResearchProgress(project.IsFinished, Find.ResearchManager.IsCurrentProject(project), (int)(project.ProgressPercent * 100f));
            var causes = new List<StallCause>();
            if (!map.listerBuildings.allBuildingsColonist.Any(building => building is Building_ResearchBench))
                causes.Add(new NoResearchBench());
            AddWorkCause(causes, map, WorkTypeDefOf.Research);
            return new OrderReading(progress, causes);
        }

        private static void AddWorkCause(List<StallCause> causes, Map map, WorkTypeDef workType)
        {
            List<Pawn> able = map.mapPawns.FreeColonistsSpawned.Where(pawn => !pawn.WorkTypeIsDisabled(workType)).ToList();
            if (!able.Any(pawn => pawn.workSettings?.WorkIsActive(workType) ?? false))
                causes.Add(new NobodyDoesWork(workType.defName, able.Count == 0));
        }
    }
}
