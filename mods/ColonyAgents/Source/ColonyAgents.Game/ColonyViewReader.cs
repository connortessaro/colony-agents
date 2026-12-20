using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class ColonyViewReader
    {
        public static ColonyView Read(Map map, IntVec3 from)
        {
            return new ColonyView
            {
                Stock = Stock(map),
                Zones = map.zoneManager.AllZones.Where(zone => zone.Cells.Count > 0).Select(zone => Zone(zone, map)).ToList(),
                Buildings = map.listerBuildings.allBuildingsColonist.Select(building => new PlacedThing(building.def.LabelCap.ToString(), building.Position.x, building.Position.z)).ToList(),
                Planned = Planned(map, ThingRequestGroup.Blueprint, BuildStage.Blueprint).Concat(Planned(map, ThingRequestGroup.BuildingFrame, BuildStage.Frame)).ToList(),
                Bills = Bills(map),
                FertileSoil = FertileSoil(map, from),
            };
        }

        private static SoilPatch? FertileSoil(Map map, IntVec3 from)
        {
            float fewestFertility = ThingDefOf.Plant_Potato.plant.fertilityMin;
            var usable = new HashSet<(int X, int Z)>();
            foreach (IntVec3 cell in CellRect.CenteredOn(from, SoilFinder.MostCellsAway).ClipInsideMap(map))
            {
                if (!cell.Fogged(map) && map.zoneManager.ZoneAt(cell) == null && map.fertilityGrid.FertilityAt(cell) >= fewestFertility && Designator_ZoneAdd.IsZoneableCell(cell, map).Accepted)
                    usable.Add((cell.x, cell.z));
            }
            return SoilFinder.Best(usable, from.x, from.z);
        }

        private static IReadOnlyList<StockReading> Stock(Map map)
        {
            return map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver)
                .Where(thing => !(thing is Corpse) && !thing.def.IsWithinCategory(ThingCategoryDefOf.StoneChunks) && !thing.Position.Fogged(map) && !thing.IsForbidden(Faction.OfPlayer))
                .GroupBy(thing => thing.GetInnerIfMinified().def)
                .Select(kind => new StockReading(kind.Key.LabelCap.ToString(), kind.Sum(thing => thing.stackCount)))
                .ToList();
        }

        private static ZoneReading Zone(Zone zone, Map map)
        {
            List<IntVec3> cells = zone.Cells;
            var bounds = new CellBox(cells.Min(cell => cell.x), cells.Min(cell => cell.z), cells.Max(cell => cell.x), cells.Max(cell => cell.z));
            switch (zone)
            {
                case Zone_Stockpile _:
                    return new StockpileZone(zone.label, cells.Count, bounds, cells.Count(cell => cell.GetFirstItem(map) == null && cell.GetEdifice(map) == null));
                case Zone_Growing growing:
                    ThingDef plant = growing.PlantDefToGrow;
                    return new GrowingZone(zone.label, cells.Count, bounds, plant.LabelCap.ToString(), cells.Count(cell => cell.GetPlant(map)?.def == plant));
                default:
                    return new OtherZone(zone.label, cells.Count, bounds);
            }
        }

        private static IEnumerable<PlannedBuild> Planned(Map map, ThingRequestGroup group, BuildStage stage)
        {
            return map.listerThings.ThingsInGroup(group)
                .Where(thing => thing.Faction == Faction.OfPlayer)
                .Select(thing => new PlannedBuild((thing.def.entityDefToBuild ?? thing.def).LabelCap.ToString(), thing.Position.x, thing.Position.z, stage));
        }

        private static IReadOnlyList<BillReading> Bills(Map map)
        {
            var bills = new List<BillReading>();
            foreach (Building building in map.listerBuildings.allBuildingsColonist)
            {
                if (!(building is IBillGiver giver))
                    continue;
                foreach (Bill bill in giver.BillStack.Bills)
                    bills.Add(new BillReading(bill.LabelCap, building.def.LabelCap.ToString(), building.Position.x, building.Position.z, Repeat(bill)) { Suspended = bill.suspended });
            }
            return bills;
        }

        private static BillRepeat Repeat(Bill bill)
        {
            if (!(bill is Bill_Production production) || production.repeatMode == BillRepeatModeDefOf.Forever)
                return new RepeatForever();
            if (production.repeatMode == BillRepeatModeDefOf.RepeatCount)
                return new RepeatCount(production.repeatCount);
            int have = production.recipe.WorkerCounter.CanCountProducts(production) ? production.recipe.WorkerCounter.CountProducts(production) : 0;
            return new RepeatUntilHave(production.targetCount, have);
        }
    }
}
