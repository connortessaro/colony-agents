using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class SoilFinderTests
    {
        private static HashSet<(int X, int Z)> Block(int fromX, int fromZ, int toX, int toZ)
        {
            var cells = new HashSet<(int X, int Z)>();
            for (int x = fromX; x <= toX; x++)
                for (int z = fromZ; z <= toZ; z++)
                    cells.Add((x, z));
            return cells;
        }

        [Fact]
        public void AWideFieldOfSoilGivesAFullPatchRightHere()
        {
            IReadOnlyList<SoilPatch> patches = SoilFinder.Best(Block(0, 0, 40, 40), 20, 20, 1);

            SoilPatch best = Assert.Single(patches);
            Assert.Equal(144, best.UsableCells);
            Assert.True(best.CellsAway <= 1);
            Assert.Equal(11, best.ToX - best.FromX);
            Assert.Equal(11, best.ToZ - best.FromZ);
        }

        [Fact]
        public void ANearPatchWithAFewGapsBeatsAFullPatchFarAway()
        {
            HashSet<(int X, int Z)> near = Block(50, 50, 61, 61);
            foreach ((int X, int Z) gap in near.Take(10).ToList())
                near.Remove(gap);
            HashSet<(int X, int Z)> far = Block(75, 50, 86, 61);
            near.UnionWith(far);

            SoilPatch best = SoilFinder.Best(near, 55, 55, 1).Single();

            Assert.Equal(134, best.UsableCells);
            Assert.Equal(50, best.FromX);
        }

        [Fact]
        public void NoSoilFindsNothing()
        {
            Assert.Empty(SoilFinder.Best(new HashSet<(int X, int Z)>(), 10, 10, 3));
        }

        [Fact]
        public void TooLittleSoilForAFarmFindsNothing()
        {
            Assert.Empty(SoilFinder.Best(Block(10, 10, 14, 15), 10, 10, 3));
        }

        [Fact]
        public void SoilBeyondTheSearchDistanceIsNotFound()
        {
            Assert.Empty(SoilFinder.Best(Block(100, 100, 120, 120), 10, 10, 3));
        }

        [Fact]
        public void SeveralPatchesNeverOverlap()
        {
            IReadOnlyList<SoilPatch> patches = SoilFinder.Best(Block(0, 0, 60, 60), 30, 30, 3);

            Assert.Equal(3, patches.Count);
            for (int first = 0; first < patches.Count; first++)
                for (int second = first + 1; second < patches.Count; second++)
                    Assert.False(Overlap(patches[first], patches[second]));
        }

        private static bool Overlap(SoilPatch a, SoilPatch b)
        {
            return a.FromX <= b.ToX && b.FromX <= a.ToX && a.FromZ <= b.ToZ && b.FromZ <= a.ToZ;
        }
    }
}
