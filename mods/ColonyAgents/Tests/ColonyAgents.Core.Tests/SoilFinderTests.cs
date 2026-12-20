using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class SoilFinderTests
    {
        private static HashSet<(int X, int Z)> Square(int fromX, int fromZ, int side)
        {
            return Enumerable.Range(fromX, side).SelectMany(x => Enumerable.Range(fromZ, side).Select(z => (x, z))).ToHashSet();
        }

        private static int UsableIn(IReadOnlySet<(int X, int Z)> usable, SoilPatch patch)
        {
            return usable.Count(cell => cell.X >= patch.FromX && cell.X <= patch.ToX && cell.Z >= patch.FromZ && cell.Z <= patch.ToZ);
        }

        [Fact]
        public void TheBestPatchIsTheFullSquareOfSoil()
        {
            SoilPatch? patch = SoilFinder.Best(Square(110, 120, SoilFinder.Side), 100, 100);

            Assert.Equal(new SoilPatch(110, 120, 117, 127, SoilFinder.Side * SoilFinder.Side, 22), patch);
            Assert.Null(SoilFinder.Best(Square(110, 120, SoilFinder.Side), 100, 100 - SoilFinder.MostCellsAway));
        }

        [Fact]
        public void TooLittleSoilMakesNoPatch()
        {
            Assert.Null(SoilFinder.Best(Square(100, 100, 5), 100, 100));
            Assert.Null(SoilFinder.Best(new HashSet<(int X, int Z)>(), 100, 100));
        }

        [Fact]
        public void OfTwoEqualPatchesTheNearerOneWins()
        {
            HashSet<(int X, int Z)> usable = Square(90, 90, SoilFinder.Side);
            usable.UnionWith(Square(102, 100, SoilFinder.Side));

            SoilPatch? patch = SoilFinder.Best(usable, 100, 100);

            Assert.Equal((102, 100), (patch!.FromX, patch.FromZ));
            Assert.Equal(2, patch.CellsAway);
        }

        [Fact]
        public void ThePatchCountsItsUsableCellsAsAPlainCountWould()
        {
            var random = new Random(7);
            for (int round = 0; round < 50; round++)
            {
                var usable = new HashSet<(int X, int Z)>();
                for (int cell = 0; cell < 5000; cell++)
                    usable.Add((random.Next(60, 141), random.Next(60, 141)));

                SoilPatch? patch = SoilFinder.Best(usable, 100, 100);

                Assert.NotNull(patch);
                Assert.Equal(UsableIn(usable, patch!), patch.UsableCells);
                Assert.Equal(SoilFinder.Side - 1, patch.ToX - patch.FromX);
                Assert.Equal(SoilFinder.Side - 1, patch.ToZ - patch.FromZ);
                Assert.InRange(patch.FromX, 100 - SoilFinder.MostCellsAway, 100 + SoilFinder.MostCellsAway);
                Assert.InRange(patch.ToZ, 100 - SoilFinder.MostCellsAway, 100 + SoilFinder.MostCellsAway);
            }
        }
    }
}
