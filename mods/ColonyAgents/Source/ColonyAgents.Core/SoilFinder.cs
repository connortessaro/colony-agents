using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record SoilPatch(int FromX, int FromZ, int ToX, int ToZ, int UsableCells, int CellsAway);

    public static class SoilFinder
    {
        public const int Side = 8;
        public const int MostCellsAway = 30;
        public const int FewestUsableCells = Side * Side / 2;

        public static SoilPatch? Best(IReadOnlySet<(int X, int Z)> usable, int fromX, int fromZ)
        {
            int left = fromX - MostCellsAway, bottom = fromZ - MostCellsAway, span = 2 * MostCellsAway + 1;
            var below = new int[span + 1, span + 1];
            for (int x = 0; x < span; x++)
                for (int z = 0; z < span; z++)
                    below[x + 1, z + 1] = below[x, z + 1] + below[x + 1, z] - below[x, z] + (usable.Contains((left + x, bottom + z)) ? 1 : 0);

            SoilPatch? best = null;
            for (int x = 0; x + Side <= span; x++)
            {
                for (int z = 0; z + Side <= span; z++)
                {
                    int usableCells = below[x + Side, z + Side] - below[x, z + Side] - below[x + Side, z] + below[x, z];
                    if (usableCells < FewestUsableCells)
                        continue;
                    var patch = new SoilPatch(left + x, bottom + z, left + x + Side - 1, bottom + z + Side - 1, usableCells,
                        new CellBox(left + x, bottom + z, left + x + Side - 1, bottom + z + Side - 1).CellsAwayFrom(fromX, fromZ));
                    if (best == null || Score(patch) > Score(best))
                        best = patch;
                }
            }
            return best;
        }

        private static int Score(SoilPatch patch)
        {
            return patch.UsableCells - patch.CellsAway;
        }
    }
}
