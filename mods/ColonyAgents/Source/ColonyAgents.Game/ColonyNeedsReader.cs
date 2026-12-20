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
            return new ColonyNeeds(
                food.UsableNutrition,
                food.ForbiddenNutrition,
                colonists.Concat(prisoners).Concat(animals).Sum(DailyFood),
                new FoodEaters(colonists.Count, prisoners.Count, animals.Count),
                BedsForColonists(map))
            {
                HasGrowingZone = growingZones.Count > 0,
                ReadyCrops = ReadyCrops(map, growingZones),
                Fuel = Fuel(map),
            };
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

        private static int BedsForColonists(Map map)
        {
            return map.listerBuildings.allBuildingsColonist
                .OfType<Building_Bed>()
                .Where(bed => bed.def.building.bed_humanlike && !bed.ForPrisoners && !bed.Medical)
                .Sum(bed => bed.SleepingSlotsCount);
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
