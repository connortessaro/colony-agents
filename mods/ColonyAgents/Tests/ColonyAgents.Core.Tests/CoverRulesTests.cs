using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class CoverRulesTests
    {
        private static Func<int, int, GroundCell?> Ground(params string[] rowsFromNorth)
        {
            int height = rowsFromNorth.Length;
            return (x, z) =>
            {
                if (z < 0 || z >= height)
                    return null;
                string row = rowsFromNorth[height - 1 - z];
                if (x < 0 || x >= row.Length)
                    return null;
                return row[x] switch
                {
                    's' => new GroundCell(false, "sandbags", 55),
                    '#' => new GroundCell(false, "granite wall", 75),
                    't' => new GroundCell(false, "oak tree", 25),
                    'x' => new GroundCell(false, "", 0),
                    _ => new GroundCell(true, "", 0),
                };
            };
        }

        private static IReadOnlyList<CoverSpot> Spots(Func<int, int, GroundCell?> ground, int askedX, int askedZ, int hostileX, int hostileZ)
        {
            return CoverRules.Spots(ground, askedX, askedZ, hostileX, hostileZ);
        }

        [Fact]
        public void TakingCoverNamesTheCellTheCoverAndHowMuchItBlocks()
        {
            var sandbags = new CoverSpot(122, 130, "sandbags", 55);
            string behind = CoverRules.TakingCover(sandbags);
            string open = CoverRules.NoCover(121, 130);

            Assert.Contains("(122,130)", behind);
            Assert.Contains("sandbags", behind);
            Assert.Contains("55%", behind);
            Assert.Contains("(122,130), behind sandbags", CoverRules.AlreadyInCover(sandbags));
            Assert.Contains("no cover", open);
            Assert.Contains(CoverRules.SearchRadius + " cells of (121,130)", open);
            Assert.Contains("retreat_to", open);
        }

        [Fact]
        public void APlaceRefusalNamesTheCellAndTheCause()
        {
            Assert.Contains("(250,10) is outside the map", CoverRules.OutsideMap(250, 10, 250, 250));
            Assert.Contains("(249,249)", CoverRules.OutsideMap(250, 10, 250, 250));
            Assert.Contains("no cell to stand on", CoverRules.NowhereToStand(5, 5));
            Assert.Contains("cannot reach (5,5)", CoverRules.CannotReach(5, 5));
            Assert.Contains("(5,5)", CoverRules.AlreadyThere(5, 5));
            Assert.Contains("(114,126)", CoverRules.Retreating(114, 126));
            Assert.Contains("no hostile", CoverRules.NoHostiles);
        }

        [Fact]
        public void AColonistStandsJustBehindSandbagsThatFaceTheHostiles()
        {
            var ground = Ground(
                ".......",
                ".......",
                "..sss..",
                ".......",
                ".......",
                ".......",
                ".......");

            CoverSpot first = Spots(ground, 3, 1, 3, 40).First();

            Assert.Equal((3, 3), (first.X, first.Z));
            Assert.Equal("sandbags", first.Cover);
            Assert.Equal(55, first.BlockPercent);
        }

        [Fact]
        public void CoverOnTheFarSideFromTheHostilesDoesNotCount()
        {
            var ground = Ground(
                ".......",
                ".......",
                "..sss..",
                ".......",
                ".......",
                ".......",
                ".......");

            IReadOnlyList<CoverSpot> spots = Spots(ground, 3, 6, 3, -40);

            Assert.Equal((3, 5), (spots[0].X, spots[0].Z));
            Assert.DoesNotContain(spots, spot => spot.Z < 4);
        }

        [Fact]
        public void CoverCountsWhenTheHostilesComeAtAnAngle()
        {
            var ground = Ground(
                ".....",
                "....s",
                ".....",
                ".....");

            CoverSpot first = Spots(ground, 3, 2, 40, 40).First();

            Assert.Equal((3, 1), (first.X, first.Z));
            Assert.Equal("sandbags", first.Cover);
        }

        [Fact]
        public void StrongerCoverComesBeforeNearerWeakerCover()
        {
            var ground = Ground(
                ".#...t.",
                ".......",
                ".......");

            IReadOnlyList<CoverSpot> spots = Spots(ground, 4, 0, 4, 40);

            Assert.Equal((1, 1), (spots[0].X, spots[0].Z));
            Assert.Equal("granite wall", spots[0].Cover);
            Assert.Equal((5, 1), (spots[1].X, spots[1].Z));
            Assert.Equal("oak tree", spots[1].Cover);
        }

        [Fact]
        public void ACellNobodyCanStandOnIsNotPicked()
        {
            var ground = Ground(
                "...s...",
                "...x...",
                ".......");

            Assert.Empty(Spots(ground, 3, 0, 3, 40));
        }

        [Fact]
        public void CoverFartherThanFourCellsFromTheAskedCellIsNotPicked()
        {
            var ground = Ground(
                "sss......",
                ".........",
                ".........");

            Assert.Empty(Spots(ground, 8, 0, 8, 40));
            Assert.NotEmpty(Spots(ground, 4, 0, 4, 40));
        }

        [Fact]
        public void OpenGroundGivesNoSpots()
        {
            var ground = Ground(
                ".....",
                ".....",
                ".....");

            Assert.Empty(Spots(ground, 2, 1, 2, 40));
        }
    }
}
