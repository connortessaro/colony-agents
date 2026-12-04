using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class HuntRulesTests
    {
        [Theory]
        [InlineData("Rat", 14, "no wild Rat is in sight: the nearest is 14 cells away. Use designate hunt with its cell")]
        [InlineData("Ibex ram", 3, "no wild Ibex ram is in sight: the nearest is 3 cells away. Use designate hunt with its cell")]
        public void AnAnimalOutOfSightIsRefusedWithWhereTheNearestOneIs(string label, int cellsAway, string expected)
        {
            Assert.Equal(expected, HuntRules.NoneInSight(label, cellsAway));
        }

        [Fact]
        public void AnAnimalThatIsNotOnTheMapIsRefusedWithoutADistance()
        {
            Assert.Equal("no wild Caribou is on the map", HuntRules.NoneOnTheMap("Caribou"));
        }
    }
}
