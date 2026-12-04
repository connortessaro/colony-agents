using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class HaulRulesTests
    {
        [Fact]
        public void AThingAlreadyInAStockpileIsRefused()
        {
            Assert.Equal("the Ammunition already lies in a stockpile, so there is nothing to haul", HaulRules.AlreadyInAStockpile("Ammunition"));
        }

        [Fact]
        public void AThingThatNoStockpileTakesIsRefused()
        {
            Assert.Equal("no stockpile takes the Hare (dead), and you cannot change what a stockpile takes", HaulRules.NoStockpileTakes("Hare (dead)"));
        }

        [Fact]
        public void AThingWhoseStockpilesAreAllFullIsRefused()
        {
            Assert.Equal("every stockpile that takes the Steel is full", HaulRules.EveryStockpileFull("Steel"));
        }
    }
}
