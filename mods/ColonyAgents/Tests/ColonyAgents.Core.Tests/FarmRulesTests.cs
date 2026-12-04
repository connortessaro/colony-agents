using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class FarmRulesTests
    {
        private static readonly SoilPatch Near = new SoilPatch(104, 118, 115, 129, 140, 9);
        private static readonly SoilPatch Far = new SoilPatch(80, 90, 91, 101, 144, 27);

        [Fact]
        public void LookingListsThePatchesBestFirstAndHowToFarmThem()
        {
            Assert.Equal(
                "fertile soil near you, best first: (104,118) to (115,129), 140 of 144 cells, 9 cells away; (80,90) to (91,101), 144 of 144 cells, 27 cells away. zone growing over one of them makes a farm",
                FarmRules.LookResult(new[] { Near, Far }));
        }

        [Fact]
        public void LookingWithNoSoilSaysSo()
        {
            Assert.Equal("you have seen no fertile soil within 30 cells with room for a farm", FarmRules.LookResult(Array.Empty<SoilPatch>()));
        }

        [Fact]
        public void TheLookResultFitsInTheRememberedResult()
        {
            var longest = new SoilPatch(-2147483, -2147483, -2147472, -2147472, 144, 30);
            Assert.True(FarmRules.LookResult(new[] { longest, longest }).Length <= RecentDecisions.MostResultCharacters);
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

        [Fact]
        public void EachExtraToolIsOfferedOnlyWhenItsSwitchIsOn()
        {
            string[] offered = { "goto", "zone", "look_soil", "start_farm" };

            Assert.Equal(new[] { "goto", "zone" }, ExperimentTools.Keep(offered, offerLookSoil: false, offerStartFarm: false));
            Assert.Equal(new[] { "goto", "zone", "look_soil" }, ExperimentTools.Keep(offered, offerLookSoil: true, offerStartFarm: false));
            Assert.Equal(new[] { "goto", "zone", "start_farm" }, ExperimentTools.Keep(offered, offerLookSoil: false, offerStartFarm: true));
        }
    }
}
