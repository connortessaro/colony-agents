using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum StorageRule { Only, Allow, Disallow }

    public enum StockpilePriority { Low = 1, Normal = 2, Preferred = 3, Important = 4, Critical = 5 }

    public abstract record ZonePick;

    public sealed record ZonePicked(string Label) : ZonePick;

    public sealed record ZoneNotPicked(string Reason) : ZonePick;

    public abstract record StorageTarget;

    public sealed record AllStorable : StorageTarget;

    public sealed record StorageCategory(string Label) : StorageTarget;

    public sealed record StorageThing(string Label) : StorageTarget;

    public sealed record NoStorageTarget(IReadOnlyList<string> Candidates) : StorageTarget;

    public static class StorageRules
    {
        public const int MostNamesShown = 12;

        private static readonly string[] EverythingWords = { "everything", "all", "anything" };

        public static ZonePick PickZone(string asked, IReadOnlyList<string> labels, string kind)
        {
            if (labels.Count == 0)
                return new ZoneNotPicked("there is no " + kind + " yet");
            string? label = labels.FirstOrDefault(each => NameMatching.Same(asked, each));
            if (label != null)
                return new ZonePicked(label);
            return new ZoneNotPicked("there is no " + kind + " named " + asked + ". " + char.ToUpperInvariant(kind[0]) + kind.Substring(1) + "s: " + string.Join(", ", labels));
        }

        public static StorageTarget PickTarget(string asked, IReadOnlyList<string> categories, IReadOnlyList<string> things)
        {
            if (EverythingWords.Any(word => NameMatching.Same(asked, word)))
                return new AllStorable();
            string? category = categories.FirstOrDefault(each => NameMatching.Same(asked, each))
                ?? categories.FirstOrDefault(each => NameMatching.Same(asked + "s", each));
            if (category != null)
                return new StorageCategory(category);
            string? thing = things.FirstOrDefault(each => NameMatching.Same(asked, each))
                ?? (asked.EndsWith("s", StringComparison.OrdinalIgnoreCase) ? things.FirstOrDefault(each => NameMatching.Same(asked.Substring(0, asked.Length - 1), each)) : null);
            if (thing != null)
                return new StorageThing(thing);
            IReadOnlyList<string> categoriesContaining = NameMatching.Matching(asked, categories);
            IReadOnlyList<string> thingsContaining = NameMatching.Matching(asked, things);
            if (categoriesContaining.Count == 1 && thingsContaining.Count == 0)
                return new StorageCategory(categoriesContaining[0]);
            if (categoriesContaining.Count == 0 && thingsContaining.Count == 1)
                return new StorageThing(thingsContaining[0]);
            return new NoStorageTarget(categoriesContaining.Concat(thingsContaining).Distinct().ToList());
        }

        public static string NotStorable(string asked, NoStorageTarget none, IReadOnlyList<string> categories)
        {
            if (none.Candidates.Count > 0)
                return asked + " could be any of: " + Listed(none.Candidates) + "; I name one of them";
            return "no category or item is called " + asked + ". Categories: " + Listed(categories);
        }

        public static string NowAccepts(string stockpile, IReadOnlyList<CategoryAccepts> categories)
        {
            return stockpile + " now accepts " + StockpileSummary.Text(categories) + "; colonists haul what it accepts there and move out what it no longer accepts when another stockpile takes it";
        }

        public static string PrioritySet(string stockpile, StockpilePriority before, StockpilePriority after)
        {
            return stockpile + " now has priority " + Word(after) + " (was " + Word(before) + "); colonists fill higher-priority stockpiles first";
        }

        public static bool TryReadRule(string word, out StorageRule rule)
        {
            return TryReadName(word, out rule);
        }

        public static bool TryReadPriority(string word, out StockpilePriority priority)
        {
            return TryReadName(word, out priority);
        }

        private static bool TryReadName<T>(string word, out T value) where T : struct, Enum
        {
            foreach (T each in Enum.GetValues<T>())
            {
                if (string.Equals(each.ToString(), word.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    value = each;
                    return true;
                }
            }
            value = default;
            return false;
        }

        public static string Word(StorageRule rule)
        {
            return rule.ToString().ToLowerInvariant();
        }

        public static string Word(StockpilePriority priority)
        {
            return priority.ToString().ToLowerInvariant();
        }

        private static string Listed(IReadOnlyList<string> names)
        {
            string shown = string.Join(", ", names.Take(MostNamesShown));
            return names.Count > MostNamesShown ? shown + ", and " + (names.Count - MostNamesShown) + " more" : shown;
        }
    }
}
