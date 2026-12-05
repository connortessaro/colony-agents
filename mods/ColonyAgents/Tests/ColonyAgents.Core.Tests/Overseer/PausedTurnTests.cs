using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PausedTurnTests
    {
        [Fact]
        public void AnEventWindowThatHoldsTheGamePausedGivesTheOverseerATurn()
        {
            Assert.True(OverseerTurn.IsDueWhilePaused(eventWindowHoldsTheGame: true, turnInFlight: false, nowMilliseconds: 5000, nextTurnRealMilliseconds: 4000));
        }

        [Fact]
        public void APauseWithNoEventWindowGivesNoTurn()
        {
            Assert.False(OverseerTurn.IsDueWhilePaused(eventWindowHoldsTheGame: false, turnInFlight: false, nowMilliseconds: 5000, nextTurnRealMilliseconds: 4000));
        }

        [Fact]
        public void ATurnAlreadyWaitingForTheModelIsNotDoubled()
        {
            Assert.False(OverseerTurn.IsDueWhilePaused(eventWindowHoldsTheGame: true, turnInFlight: true, nowMilliseconds: 5000, nextTurnRealMilliseconds: 4000));
        }

        [Fact]
        public void TheRealTimeGapBetweenTurnsStillHolds()
        {
            Assert.False(OverseerTurn.IsDueWhilePaused(eventWindowHoldsTheGame: true, turnInFlight: false, nowMilliseconds: 3000, nextTurnRealMilliseconds: 4000));
        }
    }
}
