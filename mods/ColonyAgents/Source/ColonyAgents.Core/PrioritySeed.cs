using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum PassionLevel { None, Minor, Major }

    public static class PrioritySeed
    {
        public static int Seeded(PassionLevel strongestPassion, bool workTypeDisabled, int currentPriority)
        {
            if (workTypeDisabled)
                return currentPriority;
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
