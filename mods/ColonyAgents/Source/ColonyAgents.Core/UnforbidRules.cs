using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record ForbiddenStack(string Label, int Count, bool IsMeal)
    {
        public IReadOnlyList<string> Categories { get; init; } = Array.Empty<string>();
    }

    public abstract record UnforbidPlan;

    public sealed record UnforbidThese(IReadOnlyList<int> Indexes, string Done) : UnforbidPlan;

    public sealed record UnforbidRefused(string Reason) : UnforbidPlan;

    public static class UnforbidRules
    {
        public static UnforbidPlan Plan(string what, IReadOnlyList<ForbiddenStack> forbidden)
        {
            if (forbidden.Count == 0)
                return new UnforbidRefused("nothing on the home map is forbidden");
            List<string> categories = forbidden.SelectMany(stack => stack.Categories).Distinct().ToList();
            List<string> labels = forbidden.Select(stack => stack.Label).Distinct().ToList();
            Func<ForbiddenStack, bool>? chosen = StorageRules.PickTarget(what, categories, labels) switch
            {
                AllStorable => stack => true,
                StorageCategory category => stack => stack.Categories.Contains(category.Label),
                StorageThing thing => stack => stack.Label == thing.Label,
                _ => null,
            };
            if (chosen == null)
                return new UnforbidRefused("nothing forbidden is called " + what + ". Forbidden: " + ForbiddenList(forbidden));
            List<int> indexes = Enumerable.Range(0, forbidden.Count).Where(index => chosen(forbidden[index])).ToList();
            int meals = indexes.Where(index => forbidden[index].IsMeal).Sum(index => forbidden[index].Count);
            string stacks = indexes.Count == 1 ? "1 stack" : indexes.Count + " stacks";
            string mealsText = meals > 0 ? ", " + meals + " meals among them" : "";
            return new UnforbidThese(indexes, "unforbade " + stacks + mealsText + "; colonists can haul and use them now");
        }

        private static string ForbiddenList(IReadOnlyList<ForbiddenStack> forbidden)
        {
            List<string> counted = forbidden
                .GroupBy(stack => stack.Label)
                .OrderByDescending(group => group.Sum(stack => stack.Count))
                .Select(group => group.Key + " x" + group.Sum(stack => stack.Count))
                .ToList();
            string shown = string.Join(", ", counted.Take(StorageRules.MostNamesShown));
            return counted.Count > StorageRules.MostNamesShown ? shown + ", and " + (counted.Count - StorageRules.MostNamesShown) + " more" : shown;
        }
    }
}
