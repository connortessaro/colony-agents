using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ColonyAgents.Core
{
    public sealed record Person(int Id, string Name, string Label);

    public abstract record PersonSearch;

    public sealed record PersonFound(Person Person) : PersonSearch;

    public sealed record NobodyFound : PersonSearch;

    public sealed record SeveralFound(IReadOnlyList<string> Names) : PersonSearch;

    public static class NameMatching
    {
        private static readonly Regex TrailingCell = new Regex(@"\s+at\s*\(\s*-?\d+\s*,\s*-?\d+\s*\)(\s*,\s*\(\s*-?\d+\s*,\s*-?\d+\s*\))*(\s*,\s*\d+(\s+to\s+\d+)?\s+cells?\s+away)?\s*$", RegexOptions.IgnoreCase);
        private static readonly Regex KindInParentheses = new Regex(@"\s*\(\s*(animal|item|tree|building|colonist|hostile|visitor)\s*\)", RegexOptions.IgnoreCase);

        public static IReadOnlyList<string> Matching(string asked, IReadOnlyList<string> names)
        {
            string key = Key(asked);
            if (key.Length == 0)
                return new string[0];
            List<string> exact = names.Where(name => Key(name) == key).ToList();
            if (exact.Count > 0)
                return exact;
            List<string> containing = names.Where(name => Key(name).Contains(key)).ToList();
            if (containing.Count <= 1)
                return containing;
            List<string> ending = containing.Where(name => Key(name).EndsWith(key)).ToList();
            return ending.Count == 1 ? ending : containing;
        }

        public static PersonSearch FindPerson(string asked, IReadOnlyList<Person> people)
        {
            List<Person> byLabel = people.Where(person => Same(asked, person.Label)).ToList();
            IReadOnlyList<string> matchingNames = Matching(asked, people.Select(person => person.Name).Distinct().ToList());
            List<Person> matching = byLabel.Count > 0 ? byLabel : people.Where(person => matchingNames.Contains(person.Name)).ToList();
            List<string> names = matching.Select(person => person.Name).Distinct().ToList();
            if (matching.Count == 0)
                return new NobodyFound();
            if (names.Count > 1)
                return new SeveralFound(names);
            return new PersonFound(matching[0]);
        }

        public static IReadOnlyList<string> Closest(string asked, IEnumerable<string> names, int count)
        {
            string key = Key(asked);
            List<string> askedWords = asked.ToLowerInvariant().Split(' ', '_', '-').Where(word => word.Length >= 3).ToList();
            return names.Distinct()
                .OrderByDescending(name => askedWords.Count(word => name.ToLowerInvariant().Contains(word)))
                .ThenBy(name => EditDistance(key, Key(name)))
                .ThenBy(name => name, System.StringComparer.Ordinal)
                .Take(count)
                .ToList();
        }

        public static bool Same(string asked, string name)
        {
            string key = Key(asked);
            return key.Length > 0 && key == Key(name);
        }

        public static bool AskedForThing(string asked, IEnumerable<string> namesOfThing)
        {
            string label = WithoutCellAndStackCount(asked);
            return namesOfThing.Any(name => string.Equals(name, label, System.StringComparison.OrdinalIgnoreCase)
                || name.StartsWith(label + " (", System.StringComparison.OrdinalIgnoreCase));
        }

        public static string WithoutCellAndStackCount(string label)
        {
            string trimmed = KindInParentheses.Replace(TrailingCell.Replace(label.Trim(), ""), "").TrimEnd();
            int space = trimmed.LastIndexOf(' ');
            if (space <= 0)
                return trimmed;
            string last = trimmed.Substring(space + 1);
            bool isCount = last.Length >= 2 && (last[0] == 'x' || last[0] == 'X') && last.Skip(1).All(char.IsDigit);
            return isCount ? trimmed.Substring(0, space).TrimEnd() : trimmed;
        }

        private static int EditDistance(string from, string to)
        {
            int[] previous = Enumerable.Range(0, to.Length + 1).ToArray();
            for (int fromCount = 1; fromCount <= from.Length; fromCount++)
            {
                int[] current = new int[to.Length + 1];
                current[0] = fromCount;
                for (int toCount = 1; toCount <= to.Length; toCount++)
                {
                    int replace = previous[toCount - 1] + (from[fromCount - 1] == to[toCount - 1] ? 0 : 1);
                    current[toCount] = System.Math.Min(replace, System.Math.Min(previous[toCount] + 1, current[toCount - 1] + 1));
                }
                previous = current;
            }
            return previous[to.Length];
        }

        private static string Key(string name)
        {
            return new string(KindInParentheses.Replace(TrailingCell.Replace(name, ""), "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        }
    }
}
