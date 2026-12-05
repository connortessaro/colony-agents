using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class GameTimeTests
    {
        [Theory]
        [InlineData(0, 1)]
        [InlineData(59_999, 1)]
        [InlineData(60_000, 2)]
        [InlineData(299_999, 5)]
        public void DayNumberStartsAtOneAndChangesEvery60000Ticks(int tick, int expectedDay)
        {
            Assert.Equal(expectedDay, GameTime.DayNumber(tick));
        }

        [Fact]
        public void AnHourIs2500TicksAndADayIs60000()
        {
            Assert.Equal(2500, GameTime.TicksPerHour);
            Assert.Equal(60_000, GameTime.TicksPerDay);
        }
    }
}
