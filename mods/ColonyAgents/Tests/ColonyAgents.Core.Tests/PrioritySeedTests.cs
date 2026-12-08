using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PrioritySeedTests
    {
        [Theory]
        [InlineData(PassionLevel.Major, 3, 1)]
        [InlineData(PassionLevel.Major, 0, 1)]
        [InlineData(PassionLevel.Minor, 3, 2)]
        [InlineData(PassionLevel.Minor, 0, 2)]
        [InlineData(PassionLevel.None, 3, 3)]
        [InlineData(PassionLevel.None, 0, 0)]
        [InlineData(PassionLevel.None, 4, 4)]
        public void PassionSetsThePriorityAndNoPassionLeavesIt(PassionLevel passion, int current, int seeded)
        {
            Assert.Equal(seeded, PrioritySeed.Seeded(passion, workTypeDisabled: false, currentPriority: current));
        }

        [Fact]
        public void DisabledWorkIsLeftAsItIs()
        {
            Assert.Equal(0, PrioritySeed.Seeded(PassionLevel.Major, workTypeDisabled: true, currentPriority: 0));
        }

        [Theory]
        [InlineData(PassionLevel.None, 0)]
        [InlineData(PassionLevel.None, 3)]
        [InlineData(PassionLevel.Minor, 0)]
        public void WorkThatRescuesTheDownedGoesToPriorityOneForEveryoneWhoCanDoIt(PassionLevel passion, int current)
        {
            Assert.Equal(1, PrioritySeed.Seeded(passion, workTypeDisabled: false, currentPriority: current, rescuesTheDowned: true));
        }

        [Fact]
        public void WorkThatRescuesTheDownedStaysOffForAColonistWhoCannotDoIt()
        {
            Assert.Equal(0, PrioritySeed.Seeded(PassionLevel.None, workTypeDisabled: true, currentPriority: 0, rescuesTheDowned: true));
        }

        [Fact]
        public void TheStrongestPassionOfTheRelevantSkillsCounts()
        {
            Assert.Equal(PassionLevel.Major, PrioritySeed.Strongest(new[] { PassionLevel.Minor, PassionLevel.Major, PassionLevel.None }));
            Assert.Equal(PassionLevel.Minor, PrioritySeed.Strongest(new[] { PassionLevel.None, PassionLevel.Minor }));
            Assert.Equal(PassionLevel.None, PrioritySeed.Strongest(new PassionLevel[0]));
        }
    }
}
