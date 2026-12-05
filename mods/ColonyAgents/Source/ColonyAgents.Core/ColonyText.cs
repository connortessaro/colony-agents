using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public static class ColonyText
    {
        public const string Header = "What you know about the colony and the map:";
        public const int MostLabelCharacters = 30;
        public const int MostStockKinds = 25;
        public const int MostTrees = 10;
        public const int MostWildPlants = 10;
        public const int MostWildAnimals = 10;
        public const int MostCellsAwayForPlants = 80;
        public const int MostCellsAwayForAnimals = 150;
        public const int MostBuildingKinds = 12;
        public const int MostBlueprintKinds = 8;
        public const int MostDesignationKinds = 8;
        public const int CellsShownPerKind = 3;
        public const int MostCellsAwayForColonyThings = 100;
        public const int MostZones = 8;
        public const int MostBills = 10;
        public const int MostBenchKinds = 4;
        public const int MostRecipesPerBench = 12;
        public const int MostAlerts = 8;
        public const int MostSectionCharacters = 10000;

        public static string Format(ColonyFacts colony, int fromX, int fromZ)
        {
            var text = new StringBuilder();
            text.AppendLine(Header);
            text.AppendLine("Time: " + TimeText(colony));
            text.AppendLine("Weather: " + WeatherText(colony));
            AppendBlock(text, "Stock on the map:", Capped(colony.Stock
                .Where(stock => !stock.StoneChunk)
                .OrderByDescending(stock => stock.Count)
                .ThenBy(stock => stock.Label, StringComparer.Ordinal)
                .Select(stock => WithCount(Shorten(stock.Label), stock.Count)), MostStockKinds));
            AppendBlock(text, "Nearest trees:", Nearest(colony.Trees, tree => tree.CellX, tree => tree.CellZ, tree => tree.Label, fromX, fromZ, MostTrees, MostCellsAwayForPlants)
                .Select(entry => Located(entry.item.Label, entry.item.CellX, entry.item.CellZ, entry.distance)), NoneWithin(MostCellsAwayForPlants));
            AppendBlock(text, "Nearest wild plants ready to harvest:", Nearest(colony.WildPlants, plant => plant.CellX, plant => plant.CellZ, plant => plant.Label, fromX, fromZ, MostWildPlants, MostCellsAwayForPlants)
                .Select(entry => Located(entry.item.Label, entry.item.CellX, entry.item.CellZ, entry.distance)), NoneWithin(MostCellsAwayForPlants));
            AppendBlock(text, "Nearest wild animals:", Nearest(colony.WildAnimals, animal => animal.CellX, animal => animal.CellZ, animal => animal.Label, fromX, fromZ, MostWildAnimals, MostCellsAwayForAnimals)
                .Select(entry => FormatAnimal(entry.item, entry.distance)), NoneWithin(MostCellsAwayForAnimals));
            AppendBlock(text, "Buildings:", GroupedByLabel(colony.Buildings, fromX, fromZ, MostBuildingKinds), NoneWithin(MostCellsAwayForColonyThings));
            AppendBlock(text, "Blueprints and frames:", GroupedByLabel(colony.Blueprints, fromX, fromZ, MostBlueprintKinds), NoneWithin(MostCellsAwayForColonyThings));
            AppendBlock(text, "Designations:", GroupedByLabel(colony.Designations, fromX, fromZ, MostDesignationKinds), NoneWithin(MostCellsAwayForColonyThings));
            AppendBlock(text, "Zones:", Capped(colony.Zones
                .OrderBy(zone => CellsAway(fromX, fromZ, zone.CellX, zone.CellZ))
                .ThenBy(zone => zone.Label, StringComparer.Ordinal)
                .Select(FormatZone), MostZones));
            AppendBlock(text, "Recipes at benches:", Capped(colony.Benches
                .OrderBy(bench => CellsAway(fromX, fromZ, bench.CellX, bench.CellZ))
                .ThenBy(bench => bench.Label, StringComparer.Ordinal)
                .GroupBy(bench => bench.Label)
                .Select(group => FormatBench(group.First())), MostBenchKinds));
            AppendBlock(text, "Bills:", Capped(colony.Bills.Select(FormatBill), MostBills));
            List<string> problems = Problems(colony);
            if (problems.Count > 0)
                AppendBlock(text, "Problems:", problems);
            AppendBlock(text, "Alerts:", Capped(colony.Alerts.Select(Shorten), MostAlerts));
            return text.ToString().TrimEnd('\n', '\r');
        }

        private static List<string> Problems(ColonyFacts colony)
        {
            var problems = new List<string>();
            if (colony.NoGrowingZone)
                problems.Add("no growing zone yet");
            int freeStockpileCells = colony.Zones.Sum(zone => zone.FreeCells ?? 0);
            if (colony.StacksOutsideStorage > freeStockpileCells)
                problems.Add(StorageFull(colony.StacksOutsideStorage, colony.MealsOutsideStorage, freeStockpileCells));
            if (colony.ForbiddenStacks > 0)
                problems.Add(Forbidden(colony.ForbiddenStacks, colony.ForbiddenMeals));
            return problems;
        }

        private static string StorageFull(int stacksOutside, int mealsOutside, int freeCells)
        {
            string stacks = stacksOutside == 1 ? "1 stack lies" : stacksOutside + " stacks lie";
            string meals = mealsOutside > 0 ? ", " + mealsOutside + " meals among them," : "";
            string free = freeCells == 1 ? "1 free cell" : freeCells + " free cells";
            return stacks + " outside storage" + meals + " and the stockpiles have " + free + "; a bigger stockpile zone gives them room";
        }

        private static string Forbidden(int stacks, int meals)
        {
            string stacksText = stacks == 1 ? "1 forbidden stack lies" : stacks + " forbidden stacks lie";
            string mealsText = meals > 0 ? ", " + meals + " meals among them," : "";
            return stacksText + " on the map" + mealsText + " and colonists leave them alone until I unforbid them";
        }

        internal static int CellsAway(int fromX, int fromZ, int toX, int toZ)
        {
            return (int)Math.Round(Math.Sqrt(Math.Pow(toX - fromX, 2) + Math.Pow(toZ - fromZ, 2)), MidpointRounding.AwayFromZero);
        }

        internal static string AwayText(int distance)
        {
            if (distance == 0)
                return "on your cell";
            return distance == 1 ? "1 cell away" : distance + " cells away";
        }

        public static string TimeText(ColonyFacts colony)
        {
            if (colony.Date.Length == 0)
                return "unknown";
            string days = colony.DaysSinceLanding == 1 ? "1 day" : colony.DaysSinceLanding + " days";
            return Shorten(colony.Date) + ", hour " + colony.Hour + ", " + Shorten(colony.Season) + ", " + days + " since landing";
        }

        public static string WeatherText(ColonyFacts colony)
        {
            if (colony.Weather.Length == 0)
                return "unknown";
            return Shorten(colony.Weather) + ", " + colony.OutdoorCelsius + "C outside";
        }

        private static IEnumerable<(T item, int distance)> Nearest<T>(
            IEnumerable<T> items, Func<T, int> cellX, Func<T, int> cellZ, Func<T, string> label,
            int fromX, int fromZ, int mostListed, int mostCellsAway)
        {
            return items
                .Select(item => (item, distance: CellsAway(fromX, fromZ, cellX(item), cellZ(item))))
                .Where(entry => entry.distance <= mostCellsAway)
                .OrderBy(entry => entry.distance)
                .ThenBy(entry => label(entry.item), StringComparer.Ordinal)
                .ThenBy(entry => cellX(entry.item))
                .ThenBy(entry => cellZ(entry.item))
                .Take(mostListed);
        }

        private static IEnumerable<string> GroupedByLabel(IReadOnlyList<MapThing> things, int fromX, int fromZ, int mostKinds)
        {
            return Capped(Nearest(things, thing => thing.CellX, thing => thing.CellZ, thing => thing.Label, fromX, fromZ, int.MaxValue, MostCellsAwayForColonyThings)
                .GroupBy(entry => entry.item.Label)
                .Select(group => WithCount(Shorten(group.Key), group.Count()) + " at " + string.Join(" ", group.Take(CellsShownPerKind).Select(entry => Cell(entry.item.CellX, entry.item.CellZ)))), mostKinds);
        }

        private static string Located(string label, int cellX, int cellZ, int distance)
        {
            return Shorten(label) + " at " + Cell(cellX, cellZ) + ", " + AwayText(distance);
        }

        private static string FormatAnimal(AnimalReading animal, int distance)
        {
            var parts = new List<string> { Located(animal.Label, animal.CellX, animal.CellZ, distance) };
            if (animal.Predator)
                parts.Add("predator");
            if (animal.Manhunter)
                parts.Add("manhunter");
            if (animal.Sleeping)
                parts.Add("sleeping");
            return string.Join(", ", parts);
        }

        private static string FormatZone(ZoneReading zone)
        {
            string cells = zone.CellCount == 1 ? "1 cell" : zone.CellCount + " cells";
            string free = zone.FreeCells == null ? "" : ", " + zone.FreeCells + " free";
            string storage = zone.Stockpile == null ? "" : ", priority " + StorageRules.Word(zone.Stockpile.Priority) + ", accepts " + StockpileSummary.Text(zone.Stockpile.Categories);
            return Shorten(zone.Label) + ": " + cells + free + ", at " + Cell(zone.CellX, zone.CellZ) + storage;
        }

        private static string FormatBill(BillReading bill)
        {
            string recipeAtBench = Shorten(bill.Recipe) + " at " + Shorten(bill.Bench);
            return bill.Progress.Length == 0 ? recipeAtBench : recipeAtBench + ": " + Shorten(bill.Progress);
        }

        private static string FormatBench(BenchReading bench)
        {
            string where = Shorten(bench.Label) + " at " + Cell(bench.CellX, bench.CellZ) + ": ";
            if (bench.Recipes.Count == 0)
                return where + "nothing the colony can make yet";
            string recipes = string.Join(", ", bench.Recipes.Take(MostRecipesPerBench).Select(Shorten));
            int more = bench.Recipes.Count - MostRecipesPerBench;
            return where + recipes + (more > 0 ? ", and " + more + " more" : "");
        }

        private static string NoneWithin(int cells)
        {
            return "none within " + cells + " cells";
        }

        internal static IEnumerable<string> Capped(IEnumerable<string> entries, int most)
        {
            List<string> all = entries.ToList();
            foreach (string entry in all.Take(most))
                yield return entry;
            if (all.Count > most)
                yield return "and " + (all.Count - most) + " more";
        }

        private static void AppendBlock(StringBuilder text, string header, IEnumerable<string> entries, string whenEmpty = "none")
        {
            text.AppendLine(header);
            List<string> lines = entries.ToList();
            if (lines.Count == 0)
                lines.Add(whenEmpty);
            foreach (string line in lines)
                text.AppendLine("  " + line);
        }

        private static string Cell(int cellX, int cellZ)
        {
            return "(" + cellX + "," + cellZ + ")";
        }

        private static string WithCount(string label, int count)
        {
            return count > 1 ? label + " x" + count : label;
        }

        internal static string Shorten(string label)
        {
            return label.Length <= MostLabelCharacters ? label : label.Substring(0, MostLabelCharacters - 3) + "...";
        }
    }
}
