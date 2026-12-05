using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record AreaReading(string Label, int Cells, bool IsHome);

    public abstract record AreaPick;

    public sealed record ExistingArea(string Label) : AreaPick;

    public sealed record NewArea(string Label) : AreaPick;

    public sealed record NoRestriction : AreaPick;

    public sealed record AreaRefused(string Reason) : AreaPick;

    public static class AreaRules
    {
        public const int MostAllowedAreas = 10;

        private static readonly string[] WordsForNoArea = { "anywhere", "none", "noarea", "unrestricted", "nowhere" };

        public static int AllowedAreasMade(IReadOnlyList<AreaReading> areas)
        {
            return areas.Count(area => !area.IsHome);
        }

        public static AreaPick PickForCells(string asked, IReadOnlyList<AreaReading> areas)
        {
            AreaReading? found = areas.FirstOrDefault(area => NameMatching.Same(asked, area.Label));
            if (found != null)
                return new ExistingArea(found.Label);
            if (AllowedAreasMade(areas) >= MostAllowedAreas)
                return new AreaRefused("the game allows only " + MostAllowedAreas + " allowed areas and all are made; add cells to one of them instead: " + Labels(areas));
            return new NewArea(asked.Trim());
        }

        public static AreaPick PickForRestriction(string asked, IReadOnlyList<AreaReading> areas)
        {
            if (WordsForNoArea.Any(word => NameMatching.Same(asked, word)))
                return new NoRestriction();
            IReadOnlyList<string> matching = NameMatching.Matching(asked, areas.Select(area => area.Label).ToList());
            if (matching.Count == 0)
                return new AreaRefused("there is no area called " + asked + ". Areas: " + Labels(areas) + "; allowed_area makes a new one");
            if (matching.Count > 1)
                return new AreaRefused(asked + " matches several areas: " + string.Join(", ", matching) + "; use one whole name");
            AreaReading area = areas.First(each => each.Label == matching[0]);
            if (area.Cells == 0)
                return new AreaRefused(area.Label + " has no cells, so a colonist kept in it could do nothing; add cells with allowed_area first");
            return new ExistingArea(area.Label);
        }

        public static AreaPick PickToDelete(string asked, IReadOnlyList<AreaReading> areas)
        {
            AreaReading? found = areas.FirstOrDefault(area => NameMatching.Same(asked, area.Label));
            if (found == null)
                return new AreaRefused("there is no area called " + asked + ". Areas: " + Labels(areas));
            if (found.IsHome)
                return new AreaRefused(found.Label + " is the home area, which the game does not let anyone delete");
            return new ExistingArea(found.Label);
        }

        public static string Deleted(string label, IReadOnlyList<string> colonistsLetGo)
        {
            return "deleted the allowed area " + label + (colonistsLetGo.Count == 0 ? "" : "; " + string.Join(", ", colonistsLetGo) + " were kept to it and may now go anywhere");
        }

        public static string CellsAdded(string label, int added, int total, bool made)
        {
            return (made ? "made the allowed area " + label + " and added " : "added ") + added + " cells to " + label + ", which now has " + total + " cells";
        }

        public static string Restricted(IReadOnlyList<string> colonists, AreaReading area)
        {
            return string.Join(", ", colonists) + " must now stay in " + area.Label + " (" + area.Cells + " cells)";
        }

        public static string Lifted(IReadOnlyList<string> colonists)
        {
            return string.Join(", ", colonists) + " may now go anywhere";
        }

        private static string Labels(IReadOnlyList<AreaReading> areas)
        {
            return string.Join(", ", areas.Select(area => area.Label));
        }
    }
}
