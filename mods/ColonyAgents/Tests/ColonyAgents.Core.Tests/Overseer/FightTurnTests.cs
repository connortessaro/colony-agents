using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class FightTurnTests
    {
        private const int LastTurnTick = 100000;
        private const long Now = 50000;
        private const long RealGapPassed = 40000;
        private const long RealGapNotPassed = 55000;

        private static bool TimedTurnDue(int tick, bool hostilesOnMap, long nextTurnRealMilliseconds = RealGapPassed)
        {
            int nextTurnTick = OverseerTurn.NextTimedTurnTick(LastTurnTick, hostilesOnMap);
            return OverseerTurn.IsDue(earlyTurnOwed: false, turnInFlight: false, tick, nextTurnTick, Now, nextTurnRealMilliseconds);
        }

        [Fact]
        public void InPeaceTheNextTurnComesAnEighthOfADayLater()
        {
            Assert.False(TimedTurnDue(LastTurnTick + 7499, hostilesOnMap: false));
            Assert.True(TimedTurnDue(LastTurnTick + 7500, hostilesOnMap: false));
        }

        [Fact]
        public void WhileHostilesAreOnTheMapTheNextTurnComesAfterTenSecondsOfNormalSpeed()
        {
            Assert.False(TimedTurnDue(LastTurnTick + 599, hostilesOnMap: true));
            Assert.True(TimedTurnDue(LastTurnTick + 600, hostilesOnMap: true));
        }

        [Fact]
        public void AFightTurnStillWaitsForTheRealTimeGap()
        {
            Assert.False(TimedTurnDue(LastTurnTick + 600, hostilesOnMap: true, RealGapNotPassed));
        }

        [Fact]
        public void HostilesArrivingInPeaceShortenTheWaitAlreadyRunning()
        {
            int tick = LastTurnTick + 2000;

            Assert.False(TimedTurnDue(tick, hostilesOnMap: false));
            Assert.True(TimedTurnDue(tick, hostilesOnMap: true));
        }
    }
}
