using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class RaidWatchTests
    {
        private const int Tick = 1000;
        private const int TimedTurnTick = 8000;
        private const long Now = 50000;
        private const long RealMinimumPassed = 40000;
        private const long RealMinimumNotPassed = 55000;

        private static bool Due(RaidWatch watch, bool turnInFlight = false, int tick = Tick, long nextTurnRealMilliseconds = RealMinimumPassed)
        {
            return OverseerTurn.IsDue(watch.TurnOwed, turnInFlight, tick, TimedTurnTick, Now, nextTurnRealMilliseconds);
        }

        [Fact]
        public void WithNoHostilesTheOverseerWaitsForItsTimedTurn()
        {
            var watch = new RaidWatch();

            Assert.Equal(RaidChange.None, watch.See(0));
            Assert.False(Due(watch));
            Assert.True(Due(watch, tick: TimedTurnTick));
        }

        [Fact]
        public void HostilesArrivingMakeATurnDueBeforeTheTimedTurn()
        {
            var watch = new RaidWatch();

            Assert.Equal(RaidChange.Began, watch.See(2));
            Assert.True(Due(watch));
        }

        [Fact]
        public void AnEarlyTurnStillWaitsForTheRealTimeMinimumAndForATurnInFlight()
        {
            var watch = new RaidWatch();
            watch.See(2);

            Assert.False(Due(watch, nextTurnRealMilliseconds: RealMinimumNotPassed));
            Assert.False(Due(watch, turnInFlight: true));
            Assert.True(Due(watch));
        }

        [Fact]
        public void TheOverseerWakesOnlyOncePerRaid()
        {
            var watch = new RaidWatch();
            watch.See(2);
            watch.TurnTaken();

            Assert.Equal(RaidChange.None, watch.See(2));
            Assert.Equal(RaidChange.None, watch.See(5));
            Assert.False(Due(watch));
        }

        [Fact]
        public void ARaidThatEndsBeforeTheTurnOwesNoTurn()
        {
            var watch = new RaidWatch();
            watch.See(2);

            Assert.Equal(RaidChange.Ended, watch.See(0));
            Assert.False(Due(watch));
        }

        [Fact]
        public void TheNextRaidWakesTheOverseerAgain()
        {
            var watch = new RaidWatch();
            watch.See(2);
            watch.TurnTaken();
            watch.See(0);

            Assert.Equal(RaidChange.Began, watch.See(1));
            Assert.True(Due(watch));
        }
    }
}
