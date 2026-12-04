using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum Acceptance { All, Some, None }

    public sealed record CategoryAccepts(string Label, Acceptance State)
    {
        public IReadOnlyList<CategoryAccepts> Children { get; init; } = Array.Empty<CategoryAccepts>();
    }

    public sealed record StockpileReading(StockpilePriority Priority, IReadOnlyList<CategoryAccepts> Categories);

    public static class StockpileSummary
    {
        public static string Text(IReadOnlyList<CategoryAccepts> categories)
        {
            if (categories.All(category => category.State == Acceptance.All))
                return "everything";
            if (categories.All(category => category.State == Acceptance.None))
                return "nothing";
            List<string> accepted = Parts(categories, Acceptance.All);
            List<string> refused = Parts(categories, Acceptance.None);
            return accepted.Count <= refused.Count
                ? "only " + string.Join(", ", accepted)
                : "everything but " + string.Join(", ", refused);
        }

        private static List<string> Parts(IReadOnlyList<CategoryAccepts> categories, Acceptance wanted)
        {
            var parts = new List<string>();
            foreach (CategoryAccepts category in categories)
            {
                if (category.State == wanted)
                {
                    parts.Add(category.Label);
                }
                else if (category.State == Acceptance.Some)
                {
                    List<string> wholeChildren = category.Children.Where(child => child.State == wanted).Select(child => child.Label).ToList();
                    parts.AddRange(wholeChildren.Count > 0 ? wholeChildren : new List<string> { "some " + category.Label });
                }
            }
            return parts;
        }
    }
}
