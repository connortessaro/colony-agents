using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record SoilPatch(int FromX, int FromZ, int ToX, int ToZ, int UsableCells, int CellsAway);

    public static class SoilFinder
    {
        public const int Side = 12;
        public const int MostCellsAway = 30;
        public const int FewestUsableCells = 36;

        public static IReadOnlyList<SoilPatch> Best(IReadOnlySet<(int X, int Z)> usable, int fromX, int fromZ, int most)
        {
            var candidates = new List<SoilPatch>();
            for (int left = fromX - MostCellsAway; left <= fromX + MostCellsAway - Side + 1; left++)
            {
                for (int bottom = fromZ - MostCellsAway; bottom <= fromZ + MostCellsAway - Side + 1; bottom++)
                {
                    int usableCells = UsableCellsIn(usable, left, bottom);
                    if (usableCells < FewestUsableCells)
                        continue;
                    int cellsAway = ColonyText.CellsAway(fromX, fromZ, left + Side / 2, bottom + Side / 2);
                    candidates.Add(new SoilPatch(left, bottom, left + Side - 1, bottom + Side - 1, usableCells, cellsAway));
                }
            }
            var chosen = new List<SoilPatch>();
            foreach (SoilPatch patch in candidates
                .OrderByDescending(patch => patch.UsableCells - patch.CellsAway)
                .ThenBy(patch => patch.CellsAway)
                .ThenBy(patch => patch.FromX)
                .ThenBy(patch => patch.FromZ))
            {
                if (chosen.Count >= most)
                    break;
                if (!chosen.Any(picked => Overlap(picked, patch)))
                    chosen.Add(patch);
            }
            return chosen;
        }

        private static int UsableCellsIn(IReadOnlySet<(int X, int Z)> usable, int left, int bottom)
        {
            int count = 0;
            for (int x = left; x < left + Side; x++)
                for (int z = bottom; z < bottom + Side; z++)
                    if (usable.Contains((x, z)))
                        count++;
            return count;
        }

        private static bool Overlap(SoilPatch first, SoilPatch second)
        {
            return first.FromX <= second.ToX && second.FromX <= first.ToX && first.FromZ <= second.ToZ && second.FromZ <= first.ToZ;
        }
    }
}
