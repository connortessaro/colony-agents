using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class JobEndingTests
    {
        [Theory]
        [InlineData("Succeeded", "finished")]
        [InlineData("Incompletable", "failed, it could not be completed")]
        [InlineData("InterruptOptional", "interrupted by something else")]
        [InlineData("InterruptForced", "interrupted by something else")]
        [InlineData("QueuedNoLongerValid", "dropped, it was no longer valid")]
        [InlineData("ErroredPather", "failed, it could not find a path")]
        [InlineData("Errored", "failed with an error")]
        public void EveryGameEndConditionHasPlainWords(string conditionName, string expected)
        {
            Assert.Equal(expected, JobEnding.Describe(conditionName));
        }

        [Fact]
        public void AnUnknownConditionKeepsItsName()
        {
            Assert.Equal("ended: Incompletable, Errored", JobEnding.Describe("Incompletable, Errored"));
        }
    }
}
