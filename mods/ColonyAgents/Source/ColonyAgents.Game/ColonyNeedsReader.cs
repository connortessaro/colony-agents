using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class ColonyNeedsReader
    {
        public static ColonyNeeds Read(Map map)
        {
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned.ToList();
            List<Pawn> prisoners = map.mapPawns.PrisonersOfColonySpawned;
            List<Pawn> animals = AnimalsEatingStoredFood(map);
            FoodSupply food = FoodReader.Supply(map);
            List<Zone_Growing> growingZones = map.zoneManager.AllZones.OfType<Zone_Growing>().ToList();
            List<Building_Bed> beds = ColonistBeds(map);
            return new ColonyNeeds(
                food.UsableNutrition,
                food.ForbiddenNutrition,
                colonists.Concat(prisoners).Concat(animals).Sum(DailyFood),
                new FoodEaters(colonists.Count, prisoners.Count, animals.Count),
                beds.Sum(bed => bed.SleepingSlotsCount))
            {
                HasGrowingZone = growingZones.Count > 0,
                BedsInRoofedBedrooms = beds.Where(bed => bed.GetRoom() is Room room && SettlingIn.IsRoofedBedroom(room)).Sum(bed => bed.SleepingSlotsCount),
                ReadyCrops = ReadyCrops(map, growingZones),
                Fuel = Fuel(map),
                Cooking = Cooking(map, colonists),
                FiresNearTheColony = Firefighting.NearTheColony(map).Select(Firefighting.CellOf).ToList(),
            };
        }

        private static WorkTypeDef CookingWork => DefDatabase<WorkTypeDef>.GetNamed("Cooking");

        private static CookingReading Cooking(Map map, List<Pawn> colonists)
        {
            List<Building> benches = map.listerBuildings.allBuildingsColonist.Where(SettlingIn.CooksMeals).ToList();
            return new CookingReading(
                benches.Select(bench => bench.def.LabelCap.ToString()).ToList(),
                benches.OfType<IBillGiver>().Sum(SettlingIn.MealBillsAt),
                colonists.Where(colonist => WorkSettings.DoesWork(colonist, CookingWork))
                    .Select(colonist => new WorkerPriority(colonist.Name.ToStringShort, colonist.workSettings.GetPriority(CookingWork)))
                    .ToList());
        }

        private static FuelSupply Fuel(Map map)
        {
            int wood = map.listerThings.ThingsOfDef(ThingDefOf.WoodLog)
                .Where(log => !log.Position.Fogged(map) && !log.IsForbidden(Faction.OfPlayer))
                .Sum(log => log.stackCount);
            List<WoodBurner> burners = map.listerBuildings.allBuildingsColonist
                .Where(BurnsWoodAllDay)
                .Select(building => new WoodBurner(building.def.LabelCap.ToString(), building.GetComp<CompRefuelable>().Props.fuelConsumptionRate))
                .ToList();
            return new FuelSupply(wood, burners);
        }

        private static bool BurnsWoodAllDay(Building building)
        {
            CompRefuelable? refuelable = building.GetComp<CompRefuelable>();
            if (refuelable == null || refuelable.Props.consumeFuelOnlyWhenUsed || refuelable.Props.fuelConsumptionRate <= 0f)
                return false;
            CompFlickable? flickable = building.GetComp<CompFlickable>();
            return (flickable == null || flickable.SwitchIsOn) && refuelable.Props.fuelFilter.Allows(ThingDefOf.WoodLog);
        }

        private static List<Building_Bed> ColonistBeds(Map map)
        {
            return map.listerBuildings.allBuildingsColonist
                .OfType<Building_Bed>()
                .Where(bed => bed.def.building.bed_humanlike && !bed.ForPrisoners && !bed.Medical)
                .ToList();
        }

        private static IReadOnlyList<CropReading> ReadyCrops(Map map, List<Zone_Growing> growingZones)
        {
            return growingZones
                .SelectMany(zone => zone.cells)
                .Select(cell => cell.GetPlant(map))
                .Where(plant => plant != null && plant.HarvestableNow && plant.def.plant.harvestTag == "Standard")
                .GroupBy(plant => plant!.def.LabelCap.ToString())
                .Select(group => new CropReading(group.Key, group.Count()))
                .ToList();
        }

        private static List<Pawn> AnimalsEatingStoredFood(Map map)
        {
            return map.mapPawns.SpawnedColonyAnimals.Where(animal => animal.needs?.food != null && !animal.RaceProps.Eats(FoodTypeFlags.Plant)).ToList();
        }

        private static double DailyFood(Pawn pawn)
        {
            Need_Food? food = pawn.needs?.food;
            return food == null ? 0 : food.FoodFallPerTickAssumingCategory(HungerCategory.Fed) * GenDate.TicksPerDay;
        }
    }
}
