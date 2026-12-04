using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record OverseenHostile(string Label, string Weapon, int X, int Z);

    public static class HostileText
    {
        public const int MostHostilesListed = 10;

        public static string Section(IReadOnlyList<OverseenHostile> hostiles, IReadOnlyList<string> defenders, int centerX, int centerZ)
        {
            var text = new StringBuilder();
            if (hostiles.Count == 0)
                text.Append("Hostiles on the map: none\n");
            else
                text.Append("Hostiles on the map: ").Append(hostiles.Count).Append(", nearest first\n");
            List<OverseenHostile> nearestFirst = hostiles.OrderBy(hostile => CellsAway(hostile, centerX, centerZ)).ToList();
            foreach (OverseenHostile hostile in nearestFirst.Take(MostHostilesListed))
            {
                text.Append("  ").Append(hostile.Label);
                if (hostile.Weapon.Length > 0)
                    text.Append(" with ").Append(hostile.Weapon);
                text.Append(" at (").Append(hostile.X).Append(',').Append(hostile.Z).Append("), ")
                    .Append(CellsAway(hostile, centerX, centerZ)).Append(" cells from the colony center\n");
            }
            if (nearestFirst.Count > MostHostilesListed)
                text.Append("  and ").Append(nearestFirst.Count - MostHostilesListed).Append(" more\n");
            if (defenders.Count > 0)
                text.Append("Drafted by defend: ").Append(string.Join(", ", defenders)).Append('\n');
            return text.ToString();
        }

        private static int CellsAway(OverseenHostile hostile, int centerX, int centerZ)
        {
            int dx = hostile.X - centerX;
            int dz = hostile.Z - centerZ;
            return (int)Math.Round(Math.Sqrt(dx * dx + dz * dz), MidpointRounding.AwayFromZero);
        }
    }
}
