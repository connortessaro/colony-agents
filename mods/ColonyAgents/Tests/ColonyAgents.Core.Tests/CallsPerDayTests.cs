using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class CallsPerDayTests
    {
        [Fact]
        public void LimitIsNotReachedBeforeAnyCall()
        {
            var calls = new CallsPerDay();
            Assert.False(calls.LimitReached(100, 2));
        }

        [Fact]
        public void LimitIsReachedAfterThatManyCallsOnOneDay()
        {
            var calls = new CallsPerDay();
            calls.Count(100);
            Assert.False(calls.LimitReached(200, 2));
            calls.Count(59_999);
            Assert.True(calls.LimitReached(59_999, 2));
        }

        [Fact]
        public void TheNextInGameDayStartsAtZeroCalls()
        {
            var calls = new CallsPerDay();
            calls.Count(59_000);
            calls.Count(59_500);
            Assert.True(calls.LimitReached(59_900, 2));
            Assert.False(calls.LimitReached(60_000, 2));
            calls.Count(60_000);
            Assert.False(calls.LimitReached(61_000, 2));
        }

        [Fact]
        public void GoingBackToAnEarlierDayAfterALoadStartsAtZeroCalls()
        {
            var calls = new CallsPerDay();
            calls.Count(130_000);
            calls.Count(130_100);
            Assert.False(calls.LimitReached(10_000, 2));
        }

        [Fact]
        public void ACountRestoredFromASaveKeepsTheCallsAlreadyMadeThatDay()
        {
            var beforeSave = new CallsPerDay();
            beforeSave.Count(100);
            beforeSave.Count(200);

            var afterLoad = new CallsPerDay(beforeSave.CountedDay, beforeSave.CallsOnCountedDay);

            Assert.True(afterLoad.LimitReached(300, 2));
            Assert.False(afterLoad.LimitReached(60_000, 2));
        }

        [Fact]
        public void ACountSavedBeforeAnyCallRestoresToZeroCalls()
        {
            var beforeSave = new CallsPerDay();

            var afterLoad = new CallsPerDay(beforeSave.CountedDay, beforeSave.CallsOnCountedDay);

            Assert.False(afterLoad.LimitReached(0, 1));
        }

        [Theory]
        [InlineData(250, 3, 750)]
        [InlineData(250, 1, 250)]
        [InlineData(250, 0, 250)]
        public void MostForColonyIsTheLimitPerColonistTimesTheColonistsAndNeverZeroColonists(int perColonist, int colonists, int expected)
        {
            Assert.Equal(expected, CallsPerDay.MostForColony(perColonist, colonists));
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(59_999, 1)]
        [InlineData(60_000, 2)]
        [InlineData(299_999, 5)]
        public void DayNumberStartsAtOneAndChangesEvery60000Ticks(int tick, int expectedDay)
        {
            Assert.Equal(expectedDay, CallsPerDay.DayNumber(tick));
        }
    }
}
