using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum PassionLevel { None, Minor, Major }

    public static class PrioritySeed
    {
        public static int Seeded(PassionLevel strongestPassion, bool workTypeDisabled, int currentPriority, bool rescuesTheDowned = false)
        {
            if (workTypeDisabled)
                return currentPriority;
            if (rescuesTheDowned)
                return 1;
            switch (strongestPassion)
            {
                case PassionLevel.Major: return 1;
                case PassionLevel.Minor: return 2;
                default: return currentPriority;
            }
        }

        public static PassionLevel Strongest(IEnumerable<PassionLevel> passions)
        {
            return passions.DefaultIfEmpty(PassionLevel.None).Max();
        }
    }
}
