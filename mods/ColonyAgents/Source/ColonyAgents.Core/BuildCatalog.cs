using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record BuildLock(IReadOnlyList<string> MissingResearch, IReadOnlyList<string> MissingBuildings);

    public sealed record BuildableName(string Label, BuildLock? Lock);

    public sealed record MaterialAmount(string Label, int Count);

    public sealed record MaterialChoice(string Stuff, bool UsedWithoutAsking, IReadOnlyList<MaterialCount> Materials)
    {
        public bool Enough => Materials.All(material => material.OnMap >= material.Needed);

        public int StuffOnMap => Materials.Where(material => material.Label == Stuff).Select(material => material.OnMap).DefaultIfEmpty(0).First();
    }

    public sealed record Buildable(
        string Label,
        string Category,
        int StuffCount,
        IReadOnlyList<MaterialAmount> FixedCost,
        string DefaultStuff,
        IReadOnlyList<MaterialChoice> Choices);

    public abstract record BuildingPick;

    public sealed record BuildingFound(string Label) : BuildingPick;

    public sealed record BuildingRefused(string Reason) : BuildingPick;

    public abstract record MaterialPick;

    public sealed record MaterialFound(MaterialChoice Choice) : MaterialPick;

    public sealed record MaterialRefused(string Reason) : MaterialPick;

    public static class BuildCatalog
    {
        public const string Header = "Buildings I can build";
        public const int MostCloseMatches = 3;
        public const int MostMatchesNamed = 5;
        public const int MostMaterialsNamed = 6;
        public const int MostStuffShown = 8;

        public static BuildingPick PickBuilding(string asked, IReadOnlyList<BuildableName> buildings, string kind = "building")
        {
            List<string> labels = buildings.Select(building => building.Label).Distinct().ToList();
            IReadOnlyList<string> matching = NameMatching.Matching(asked, labels);
            if (matching.Count == 0)
                return new BuildingRefused("there is no " + kind + " called " + asked + "; the closest are " + string.Join(", ", NameMatching.Closest(asked, labels, MostCloseMatches)));
            if (matching.Count > 1)
            {
                List<string> open = matching.Where(label => CanBuildNow(label, buildings)).ToList();
                if (open.Count == 1)
                    return new BuildingFound(open[0]);
                return new BuildingRefused(asked + " matches several " + kind + "s: " + string.Join(", ", matching.Take(MostMatchesNamed)) + "; use one whole label");
            }
            string found = matching[0];
            if (CanBuildNow(found, buildings))
                return new BuildingFound(found);
            BuildLock locked = buildings.First(building => building.Label == found).Lock!;
            return new BuildingRefused(LockRefusal(found, locked));
        }

        public static string LockRefusal(string label, BuildLock locked)
        {
            var needs = new List<string>();
            if (locked.MissingResearch.Count > 0)
                needs.Add("research first: " + string.Join(", ", locked.MissingResearch));
            if (locked.MissingBuildings.Count > 0)
                needs.Add(string.Join(" and ", locked.MissingBuildings.Select(BuildRules.WithArticle)) + " built first");
            if (needs.Count == 0)
                return "the game does not allow building " + BuildRules.WithArticle(label) + " now";
            return BuildRules.WithArticle(label) + " cannot be built yet: it needs " + string.Join(", and ", needs);
        }

        public static MaterialPick PickMaterial(Buildable building, string asked)
        {
            if (building.Choices.Count == 0)
                return new MaterialRefused("the game knows no material to build " + BuildRules.WithArticle(building.Label) + " from");
            if (building.DefaultStuff.Length == 0)
                return new MaterialFound(building.Choices[0]);
            if (asked.Length > 0)
                return AskedMaterial(building, asked);
            MaterialChoice? enough = building.Choices
                .Where(choice => choice.UsedWithoutAsking)
                .OrderByDescending(choice => choice.Stuff == building.DefaultStuff)
                .ThenByDescending(choice => choice.StuffOnMap)
                .FirstOrDefault(choice => choice.Enough);
            return new MaterialFound(enough ?? building.Choices.FirstOrDefault(choice => choice.Stuff == building.DefaultStuff) ?? building.Choices[0]);
        }

        public static string Section(IReadOnlyList<Buildable> buildings, IReadOnlyList<MaterialAmount> stuffOnMap)
        {
            var text = new StringBuilder();
            text.Append(Header).Append(" (cost of one; a bare number is that much of one stuff; * means the colony lacks the material now):\n");
            if (buildings.Count == 0)
                text.Append("  none\n");
            foreach (IGrouping<string, Buildable> category in buildings.GroupBy(building => building.Category))
                text.Append("  ").Append(category.Key).Append(": ").Append(string.Join(", ", category.Select(CostText))).Append('\n');
            List<string> stuff = stuffOnMap.OrderByDescending(material => material.Count).Take(MostStuffShown).Select(material => material.Label + " " + material.Count).ToList();
            text.Append("Stuff on the map: ").Append(stuff.Count == 0 ? "none" : string.Join(", ", stuff));
            return text.ToString();
        }

        private static bool CanBuildNow(string label, IReadOnlyList<BuildableName> buildings)
        {
            return buildings.Any(building => building.Label == label && building.Lock == null);
        }

        private static MaterialPick AskedMaterial(Buildable building, string asked)
        {
            IReadOnlyList<string> matching = NameMatching.Matching(asked, building.Choices.Select(choice => choice.Stuff).ToList());
            if (matching.Count == 1)
                return new MaterialFound(building.Choices.First(choice => choice.Stuff == matching[0]));
            if (matching.Count > 1)
                return new MaterialRefused(asked + " matches several materials: " + string.Join(", ", matching.Take(MostMatchesNamed)) + "; use one whole label");
            List<string> onMap = building.Choices
                .Where(choice => choice.StuffOnMap > 0)
                .OrderByDescending(choice => choice.StuffOnMap)
                .Select(choice => choice.Stuff)
                .Take(MostMaterialsNamed)
                .ToList();
            string offered = onMap.Count == 0
                ? "the colony has none of the materials it can be made of"
                : "the colony has " + string.Join(", ", onMap) + " that it can be made of";
            return new MaterialRefused(BuildRules.WithArticle(building.Label) + " cannot be made of " + asked + "; " + offered);
        }

        private static string CostText(Buildable building)
        {
            var parts = new List<string>();
            if (building.StuffCount > 0)
                parts.Add(building.StuffCount.ToString());
            parts.AddRange(building.FixedCost.Select(material => material.Count + " " + material.Label));
            string cost = parts.Count == 0 ? building.Label : building.Label + " " + string.Join("+", parts);
            return building.Choices.Any(choice => choice.Enough) ? cost : cost + "*";
        }
    }
}
