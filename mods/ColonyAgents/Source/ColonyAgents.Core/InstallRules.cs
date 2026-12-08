using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public static class InstallRules
    {
        public static string NoSuchItem(string item, IReadOnlyList<string> waiting)
        {
            if (waiting.Count == 0)
                return "nothing is waiting to be placed, so there is no " + item + " to install; art comes from a bill at an art bench, such as make small sculpture";
            return "there is no " + item + " waiting to be placed. Waiting: " + string.Join(", ", waiting.Distinct());
        }

        public static string CannotPlace(string item, int x, int z, string reason)
        {
            return "the " + item + " cannot go at (" + x + "," + z + "): " + reason;
        }

        public static Done Placed(string item, int x, int z)
        {
            return new Done("the " + item + " will be placed at (" + x + "," + z + ") by a colonist with Construction work");
        }
    }
}
