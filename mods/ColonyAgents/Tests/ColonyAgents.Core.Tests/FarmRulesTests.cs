using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class FarmRulesTests
    {
        private static readonly SoilPatch Near = new SoilPatch(104, 118, 115, 129, 140, 9);

        [Fact]
        public void NoSoilSaysHowFarItLooked()
        {
            Assert.Equal("the colony has seen no fertile soil within 30 cells of its center with room for a farm", FarmRules.NoSoil());
        }

        [Fact]
        public void StartingAFarmSaysWhereWhatAndWhoSowsIt()
        {
            Assert.Equal(
                "started the colony farm: a growing zone of 140 cells from (104,118) to (115,129), 9 cells away, for rice; Stanley now does Growing work first",
                FarmRules.Started(Near, "rice", "Stanley"));
        }

        [Fact]
        public void StartingAFarmNobodyCanSowSaysSo()
        {
            Assert.Equal(
                "started the colony farm: a growing zone of 140 cells from (104,118) to (115,129), 9 cells away, for rice; nobody in the colony can do Growing work, so nobody will sow it",
                FarmRules.Started(Near, "rice", null));
        }

        [Fact]
        public void ASecondFarmIsRefused()
        {
            Assert.Equal("the colony already has a farm: a growing zone of 96 cells at (110,120)", FarmRules.AlreadyHaveFarm(96, 110, 120));
        }

        [Fact]
        public void TheBestGrowerIsTheMostSkilledWhoCanGrow()
        {
            Assert.Equal("Stanley", FarmRules.BestGrower(new[]
            {
                new GrowerCandidate("Anna", 0, true),
                new GrowerCandidate("Shad", 9, false),
                new GrowerCandidate("Stanley", 1, true),
            }));
        }

        [Fact]
        public void NoGrowerWhenNobodyCanGrow()
        {
            Assert.Null(FarmRules.BestGrower(new[] { new GrowerCandidate("Shad", 9, false) }));
        }
    }
}
