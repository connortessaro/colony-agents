using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed class RecentThoughts
    {
        public const int MostRemembered = 5;
        public const int MostCharacters = 300;

        private readonly List<string> thoughts = new List<string>();

        public IReadOnlyList<string> All => thoughts;

        public static string Cut(string written)
        {
            return SafeText.CleanAndCut(written, MostCharacters);
        }

        public void Add(string thought)
        {
            string kept = Cut(thought);
            if (kept.Length == 0)
                return;
            thoughts.Add(kept);
            while (thoughts.Count > MostRemembered)
                thoughts.RemoveAt(0);
        }

        public void AddSaved(IEnumerable<string> saved)
        {
            foreach (string thought in saved)
                Add(thought);
        }
    }
}
