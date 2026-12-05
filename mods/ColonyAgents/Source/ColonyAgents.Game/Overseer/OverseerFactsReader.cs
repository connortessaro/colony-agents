using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class OverseerFactsReader
    {
        private const int SoilPatchesShown = 2;
        private const int TicksPerDay = 60000;

        public static OverseerFacts Read(Map map, List<Pawn> colonists, HashSet<int> defenders, IReadOnlyList<Trouble> troubles, ResearchPace researchPace)
        {
            IntVec3 center = Center(colonists);
            List<Pawn> prisoners = map.mapPawns.PrisonersOfColonySpawned;
            List<Pawn> animalsEatingStoredFood = AnimalsEatingStoredFood(map);
            FoodSupply food = FoodReader.Supply(map);
            return new OverseerFacts(
                colonists.Select(Overseen).ToList(),
                ColonyReader.Read(colonists[0]),
                center.x,
                center.z)
            {
                FoodNutrition = food.UsableNutrition,
                ForbiddenFoodNutrition = food.ForbiddenNutrition,
                FoodNutritionPerDay = colonists.Concat(prisoners).Concat(animalsEatingStoredFood).Sum(DailyFood),
                PrisonersEating = prisoners.Count,
                AnimalsEatingStoredFood = animalsEatingStoredFood.Count,
                Soil = Farming.BestSoil(map, center, SoilPatchesShown),
                Hostiles = Defense.Overseen(map),
                Defenders = Defense.DraftedDefenders(map, defenders).Select(pawn => pawn.Name.ToStringShort).ToList(),
                Defenses = DefensesReader.Read(map),
                EnclosedRooms = Shelter.EnclosedRooms(map),
                Weapons = Arming.LooseWeapons(map, center),
                Events = ChoiceLetters.OpenEvents(),
                RecentLetters = ChoiceLetters.RecentLetters(),
                CanBuild = Buildables.CanBuildNow(map),
                StuffOnMap = Buildables.StuffOnMap(map),
                Troubles = troubles,
                Medicine = MedicalCare.MedicineOnMap(map),
                Beds = MedicalCare.Beds(map),
                Research = Researching.Read(map, colonists, researchPace),
                PowerNets = PowerLines.Nets(map),
                Unpowered = PowerLines.Unpowered(map),
                Temperatures = RoomTemperatures.Read(map, colonists),
                Routines = Routines.Read(map, colonists),
                Clothing = Clothing.Read(colonists),
                Prison = Prisons.Read(map, center),
                Moods = MoodReader.Read(map, colonists),
                Animals = Animals.Read(map, center),
                Traders = Trading.Read(map, colonists),
            };
        }

        private static OverseenColonist Overseen(Pawn pawn)
        {
            return new OverseenColonist(
                pawn.Name.ToStringShort,
                pawn.ageTracker.AgeBiologicalYears,
                ColonistReader.JobReport(pawn),
                Percent(pawn.needs?.food?.CurLevelPercentage),
                Percent(pawn.needs?.mood?.CurLevelPercentage),
                BodyReader.HealthPercent(pawn))
            {
                Traits = BodyReader.Traits(pawn),
                Skills = BodyReader.Skills(pawn),
                Work = WorkSettings.Priorities(pawn),
                Weapon = Hands.Weapon(pawn),
                CanDoViolence = !pawn.WorkTagIsDisabled(WorkTags.Violent),
                CanShoot = !pawn.WorkTagIsDisabled(WorkTags.Shooting),
                Downed = pawn.Downed,
                Bed = BodyReader.Bed(pawn),
                Conditions = BodyReader.CareConditions(pawn),
                HoursUntilBleedingOut = BodyReader.HoursUntilBleedingOut(pawn),
                X = pawn.Position.x,
                Z = pawn.Position.z,
                Drafted = pawn.Drafted,
                RoundsLeft = Ammo.RoundsLeft(pawn),
            };
        }

        private static List<Pawn> AnimalsEatingStoredFood(Map map)
        {
            return map.mapPawns.SpawnedColonyAnimals.Where(animal => animal.needs?.food != null && !animal.RaceProps.Eats(FoodTypeFlags.Plant)).ToList();
        }

        private static double DailyFood(Pawn pawn)
        {
            Need_Food? food = pawn.needs?.food;
            return food == null ? 0 : food.FoodFallPerTickAssumingCategory(HungerCategory.Fed) * TicksPerDay;
        }

        private static int Percent(float? level)
        {
            return level == null ? 0 : (int)Math.Round(level.Value * 100f, MidpointRounding.AwayFromZero);
        }

        internal static IntVec3 Center(List<Pawn> colonists)
        {
            return new IntVec3((int)Math.Round(colonists.Average(each => each.Position.x)), 0, (int)Math.Round(colonists.Average(each => each.Position.z)));
        }
    }
}
