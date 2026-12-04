using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class NameMatchingTests
    {
        [Theory]
        [InlineData("Wood x10", "Wood")]
        [InlineData("Arrow (stone) x40", "Arrow (stone)")]
        [InlineData("Steel", "Steel")]
        [InlineData("Wood x", "Wood x")]
        [InlineData("Box x2y", "Box x2y")]
        [InlineData("x5", "x5")]
        [InlineData("  Wood x10  ", "Wood")]
        [InlineData("Ostrich at (124,94)", "Ostrich")]
        [InlineData("Wood x40 at (160,136)", "Wood")]
        [InlineData("wild boar at ( 3 , -4 )", "wild boar")]
        [InlineData("at (1,2)", "at (1,2)")]
        public void ALabelCopiedFromThePromptLosesItsCellAndStackCount(string asked, string expected)
        {
            Assert.Equal(expected, NameMatching.WithoutCellAndStackCount(asked));
        }

        [Theory]
        [InlineData("Crafting spot at (124,126)")]
        [InlineData("crafting spot at ( 124 , 126 )")]
        [InlineData("Crafting spot")]
        public void ABenchNameCopiedWithItsCellStillMatchesTheBench(string asked)
        {
            Assert.Equal(new[] { "Crafting spot" }, NameMatching.Matching(asked, new[] { "Crafting spot", "Butcher spot" }));
        }
    }
}
