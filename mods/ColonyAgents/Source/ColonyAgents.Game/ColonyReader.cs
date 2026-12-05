using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class ColonyReader
    {
        private static readonly FieldInfo? ActiveAlertsField = typeof(AlertsReadout).GetField("activeAlerts", BindingFlags.NonPublic | BindingFlags.Instance);

        public static ColonyFacts Read(Pawn pawn)
        {
            Map? map = pawn.MapHeld;
            if (map == null)
                return new ColonyFacts();
            List<Plant> harvestablePlants = map.listerThings.ThingsInGroup(ThingRequestGroup.HarvestablePlant).OfType<Plant>().ToList();
            List<Thing> stacksOutsideStorage = StacksOutsideStorage(map);
            List<Thing> forbidden = Allowing.ForbiddenInSight(map);
            return TimeAndWeather(pawn) with
            {
                Stock = Stock(map),
                Trees = harvestablePlants
                    .Where(plant => plant.def.plant.IsTree)
                    .Select(plant => AtPosition(plant.def.LabelCap.ToString(), plant))
                    .ToList(),
                WildPlants = harvestablePlants
                    .Where(plant => !plant.def.plant.IsTree && !plant.sown && plant.HarvestableNow)
                    .Select(plant => AtPosition(plant.def.LabelCap.ToString(), plant))
                    .ToList(),
                WildAnimals = WildAnimals(map),
                Buildings = map.listerBuildings.allBuildingsColonist
                    .Select(building => AtPosition(building.def.LabelCap.ToString(), building))
                    .ToList(),
                Blueprints = map.listerThings.ThingsInGroup(ThingRequestGroup.Blueprint)
                    .Concat(map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingFrame))
                    .Where(thing => thing.Faction == Faction.OfPlayer)
                    .Select(thing => AtPosition(thing.def.LabelCap.ToString(), thing))
                    .ToList(),
                Designations = map.designationManager.AllDesignations
                    .Select(designation => new MapThing(designation.def.defName, designation.target.Cell.x, designation.target.Cell.z))
                    .ToList(),
                Zones = map.zoneManager.AllZones
                    .Select(zone => new ZoneReading(zone.label, zone.CellCount, zone.Position.x, zone.Position.z)
                    {
                        FreeCells = FreeStockpileCells(zone, map),
                        Stockpile = zone is Zone_Stockpile stockpile ? Stockpiles.Reading(stockpile) : null,
                    })
                    .ToList(),
                StacksOutsideStorage = stacksOutsideStorage.Count,
                MealsOutsideStorage = stacksOutsideStorage.Where(thing => thing.def.IsIngestible && thing.def.ingestible.IsMeal).Sum(thing => thing.stackCount),
                ForbiddenStacks = forbidden.Count,
                ForbiddenMeals = forbidden.Where(Allowing.IsMeal).Sum(thing => thing.stackCount),
                Benches = Bills.BenchesNearestFirst(map, pawn.Position)
                    .Select(bench => new BenchReading(Bills.BenchLabel(bench), bench.Position.x, bench.Position.z, Bills.OfferedRecipes(bench)))
                    .ToList(),
                Bills = BillsOnBenches(map),
                NoGrowingZone = !map.zoneManager.AllZones.OfType<Zone_Growing>().Any(),
                Alerts = Alerts(),
            };
        }

        private static int? FreeStockpileCells(Zone zone, Map map)
        {
            if (!(zone is Zone_Stockpile))
                return null;
            return zone.Cells.Count(cell => cell.GetFirstItem(map) == null && cell.GetEdifice(map) == null);
        }

        private static List<Thing> StacksOutsideStorage(Map map)
        {
            return map.listerHaulables.ThingsPotentiallyNeedingHauling()
                .Where(thing => thing.Spawned && !thing.IsInAnyStorage() && !thing.Position.Fogged(map))
                .ToList();
        }

        public static ColonyFacts TimeAndWeather(Pawn pawn)
        {
            Map? map = pawn.MapHeld;
            if (map == null)
                return new ColonyFacts();
            return new ColonyFacts
            {
                Date = GenDate.DateFullStringAt(GenTicks.TicksAbs, Find.WorldGrid.LongLatOf(map.Tile)),
                Hour = GenLocalDate.HourOfDay(map),
                Season = GenLocalDate.Season(map).Label(),
                DaysSinceLanding = GenDate.DaysPassedSinceSettle,
                Weather = map.weatherManager.curWeather.LabelCap.ToString(),
                OutdoorCelsius = (int)Math.Round(map.mapTemperature.OutdoorTemp, MidpointRounding.AwayFromZero),
            };
        }

        private static MapThing AtPosition(string label, Thing thing)
        {
            return new MapThing(label, thing.Position.x, thing.Position.z);
        }

        private static IReadOnlyList<StockReading> Stock(Map map)
        {
            return map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver)
                .GroupBy(thing => thing.def)
                .Select(group => new StockReading(group.Key.LabelCap.ToString(), group.Sum(thing => thing.stackCount))
                {
                    StoneChunk = group.Key.IsWithinCategory(ThingCategoryDefOf.StoneChunks),
                })
                .ToList();
        }

        private static IReadOnlyList<AnimalReading> WildAnimals(Map map)
        {
            return map.mapPawns.AllPawnsSpawned
                .Where(other => other.IsAnimal && other.Faction == null)
                .Select(animal => new AnimalReading(
                    animal.LabelNoCount.CapitalizeFirst(),
                    animal.Position.x,
                    animal.Position.z,
                    animal.RaceProps.predator,
                    animal.InAggroMentalState,
                    !animal.Awake()))
                .ToList();
        }

        private static IReadOnlyList<BillReading> BillsOnBenches(Map map)
        {
            var bills = new List<BillReading>();
            foreach (Building building in map.listerBuildings.allBuildingsColonist)
            {
                if (!(building is IBillGiver giver))
                    continue;
                foreach (Bill bill in giver.BillStack.Bills)
                    bills.Add(new BillReading(bill.LabelCap, building.LabelCapNoCount, Progress(bill)));
            }
            return bills;
        }

        private static string Progress(Bill bill)
        {
            var parts = new List<string>();
            if (bill is Bill_Production production)
            {
                if (production.repeatMode == BillRepeatModeDefOf.Forever)
                    parts.Add("forever");
                else if (production.repeatMode == BillRepeatModeDefOf.RepeatCount)
                    parts.Add(production.repeatCount + " left");
                else if (production.repeatMode == BillRepeatModeDefOf.TargetCount)
                    parts.Add("have " + production.recipe.WorkerCounter.CountProducts(production) + " of " + production.targetCount + " " + Bills.ProductName(production));
                if (production.paused)
                    parts.Add("paused");
            }
            if (bill is Bill_ProductionWithUft withUnfinished && withUnfinished.BoundUft != null)
                parts.Add("started");
            if (bill.suspended)
                parts.Add("suspended");
            return string.Join(", ", parts);
        }

        private static IReadOnlyList<string> Alerts()
        {
            if (ActiveAlertsField == null || !(Find.UIRoot is UIRoot_Play play))
                return Array.Empty<string>();
            if (!(ActiveAlertsField.GetValue(play.alerts) is List<Alert> active))
                return Array.Empty<string>();
            return active
                .OrderByDescending(alert => alert.Priority)
                .Select(alert => alert.Label.Replace('\n', ' ').Trim())
                .Where(label => label.Length > 0)
                .ToList();
        }
    }
}
