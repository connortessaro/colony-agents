using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record CropReading(string Label, int Count);

    public sealed record WorkerPriority(string Name, int Priority);

    public sealed record CookingReading(IReadOnlyList<string> Benches, int MealBills, IReadOnlyList<WorkerPriority> Cooks);

    public sealed record ColonyNeeds(double FoodNutrition, double ForbiddenFoodNutrition, double FoodNutritionPerDay, FoodEaters Eaters, int BedsForColonists)
    {
        public bool HasGrowingZone { get; init; }
        public int BedsInRoofedBedrooms { get; init; }
        public IReadOnlyList<CropReading> ReadyCrops { get; init; } = Array.Empty<CropReading>();
        public FuelSupply? Fuel { get; init; }
        public CookingReading? Cooking { get; init; }
        public IReadOnlyList<FireCell> FiresNearTheColony { get; init; } = Array.Empty<FireCell>();
        public int FiresNearTheColonyWhenILastLooked { get; init; }
    }

    public static class WorkAndNeedsText
    {
        public const int MostCropKindsShown = 5;

        public static void Append(StringBuilder text, ColonistFacts facts)
        {
            if (facts.WorkPriorities.Count > 0)
            {
                text.AppendLine("My work priorities, 1 first (RimWorld picks my jobs from these, in this order):");
                foreach (string line in PriorityLines(facts.WorkPriorities))
                    text.AppendLine("  " + line);
            }
            if (facts.Schedule.Count == ScheduleRules.HoursPerDay)
                text.AppendLine("My schedule: " + ScheduleRules.Describe(facts.Schedule) + "; hour " + facts.Colony.Hour + " is " + ScheduleRules.Word(facts.Schedule[facts.Colony.Hour % ScheduleRules.HoursPerDay]) + ".");
            if (facts.ColonyNeeds is ColonyNeeds needs)
            {
                text.AppendLine("Colony needs:");
                if (needs.FiresNearTheColony.Count > 0)
                    text.AppendLine("  Fire near the colony at " + FireRules.NearestFirst(facts.CellX, facts.CellZ, needs.FiresNearTheColony)
                        + FireRules.SinceILastLooked(needs.FiresNearTheColonyWhenILastLooked, needs.FiresNearTheColony.Count));
                text.AppendLine("  " + FoodText.Line(needs.FoodNutrition, needs.ForbiddenFoodNutrition, needs.FoodNutritionPerDay, needs.Eaters));
                text.AppendLine("  Beds: " + BedsText(needs));
                text.AppendLine("  Crops ready to harvest: " + CropsText(needs));
                if (needs.Fuel is FuelSupply fuel)
                    text.AppendLine("  Fuel: " + FuelText.Line(fuel));
                if (WarmClothesText(facts) is string warmClothes)
                    text.AppendLine("  Warm clothes: " + warmClothes);
                if (needs.Cooking is CookingReading cooking)
                    text.AppendLine("  Cooking: " + CookingText(cooking));
            }
        }

        private static string BedsText(ColonyNeeds needs)
        {
            string beds = needs.BedsForColonists + " for " + needs.Eaters.Colonists + (needs.Eaters.Colonists == 1 ? " colonist" : " colonists");
            return needs.BedsForColonists == 0 ? beds : beds + ", " + needs.BedsInRoofedBedrooms + " in a roofed bedroom";
        }

        private static string CookingText(CookingReading cooking)
        {
            string benches = string.Join(", ", cooking.Benches.GroupBy(bench => bench).Select(same => same.Count() == 1 ? same.Key : same.Key + " x" + same.Count()));
            string kitchen = cooking.Benches.Count == 0
                ? "no campfire or stove yet"
                : cooking.MealBills == 0
                    ? benches + ", no meal bill yet"
                    : (cooking.MealBills == 1 ? "1 meal bill" : cooking.MealBills + " meal bills") + " at " + benches;
            string cooks = cooking.Cooks.Count == 0
                ? "nobody has Cooking work"
                : "Cooking work: " + string.Join(", ", cooking.Cooks.OrderBy(cook => cook.Priority).ThenBy(cook => cook.Name).Select(cook => cook.Name + " " + cook.Priority));
            return kitchen + "; " + cooks;
        }

        private static string? WarmClothesText(ColonistFacts facts)
        {
            if (!(facts.Comfort is ComfortRange comfort) || !(facts.Colony.Seasons is SeasonOutlook seasons))
                return null;
            List<int> comfortableDownTo = new[] { comfort.MinCelsius }
                .Concat(facts.OtherColonists.Select(other => other.ComfortableDownToCelsius).OfType<int>())
                .ToList();
            int dressed = comfortableDownTo.Count(lowest => lowest <= seasons.ColdestCelsius);
            return dressed + " of " + comfortableDownTo.Count + (comfortableDownTo.Count == 1 ? " colonist" : " colonists")
                + " dressed for " + seasons.ColdestCelsius + "C, the coldest the year gets";
        }

        public static IEnumerable<string> PriorityLines(IReadOnlyList<WorkPriorityReading> priorities)
        {
            foreach (IGrouping<int, WorkPriorityReading> level in priorities.Where(work => !work.CannotDo && work.Priority > 0).GroupBy(work => work.Priority).OrderBy(group => group.Key))
                yield return level.Key + ": " + string.Join(", ", level.Select(work => work.WorkType));
            List<string> off = priorities.Where(work => !work.CannotDo && work.Priority == 0).Select(work => work.WorkType).ToList();
            if (off.Count > 0)
                yield return "not doing: " + string.Join(", ", off);
            List<string> cannot = priorities.Where(work => work.CannotDo).Select(work => work.WorkType).ToList();
            if (cannot.Count > 0)
                yield return "cannot do: " + string.Join(", ", cannot);
        }

        private static string CropsText(ColonyNeeds needs)
        {
            if (needs.ReadyCrops.Count == 0)
                return needs.HasGrowingZone ? "none" : "none; the colony has no growing zone";
            IEnumerable<string> shown = needs.ReadyCrops.OrderByDescending(crop => crop.Count).Select(crop => crop.Label + " x" + crop.Count);
            return string.Join(", ", ColonyText.Capped(shown.ToList(), MostCropKindsShown));
        }
    }
}
