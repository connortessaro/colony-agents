using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public abstract record ColonistsPick;

    public sealed record ColonistsFound(IReadOnlyList<string> Names) : ColonistsPick;

    public sealed record ColonistsRefused(string Reason) : ColonistsPick;

    public static class ColonistsPicking
    {
        private static readonly string[] WordsForEveryone = { "all", "everyone", "allcolonists", "everybody" };

        public static ColonistsPick Pick(string asked, IReadOnlyList<string> names)
        {
            if (WordsForEveryone.Any(word => NameMatching.Same(asked, word)))
                return new ColonistsFound(names);
            List<string> found = names.Where(name => NameMatching.Same(asked, name)).ToList();
            if (found.Count == 0)
                return new ColonistsRefused("there is no colonist named " + asked + ". Colonists: " + string.Join(", ", names) + ", or all");
            return new ColonistsFound(found.Take(1).ToList());
        }
    }
}
