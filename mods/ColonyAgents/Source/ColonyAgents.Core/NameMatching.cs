using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public static class NameMatching
    {
        public static bool Same(string asked, string name)
        {
            string key = Key(asked);
            return key.Length > 0 && key == Key(name);
        }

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

        private static string Key(string name)
        {
            return new string(name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        }
    }
}
