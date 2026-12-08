using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PawnWakePacingTests
    {
        [Theory]
        [InlineData(0, 10)]
        [InlineData(1, 10)]
        [InlineData(2, 20)]
        [InlineData(3, 30)]
        [InlineData(4, 30)]
        [InlineData(50, 30)]
        public void WaitGrowsWithEachAnswerThatChangedNothingUntilTheLimit(int unchangedStreak, int expectedSeconds)
        {
            Assert.Equal(expectedSeconds, PawnWakePacing.WaitSecondsAfterAnswer(unchangedStreak));
        }

        [Fact]
        public void WaitAfterAFailureIsLongerThanTheBaseWait()
        {
            Assert.True(PawnWakePacing.AfterFailureWaitSeconds > PawnWakePacing.BaseWaitSeconds);
        }
    }
}
