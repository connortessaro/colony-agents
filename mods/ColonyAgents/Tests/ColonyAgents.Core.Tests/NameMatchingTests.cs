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
        public void ALabelCopiedFromThePromptLosesItsStackCount(string asked, string expected)
        {
            Assert.Equal(expected, NameMatching.WithoutStackCount(asked));
        }
    }
}
