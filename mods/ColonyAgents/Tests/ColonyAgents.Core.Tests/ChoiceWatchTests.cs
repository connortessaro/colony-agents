using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ChoiceWatchTests
    {
        private const int Tick = 1000;
        private const int TimedTurnTick = 8000;
        private const long Now = 50000;
        private const long RealMinimumPassed = 40000;

        private static bool Due(ChoiceWatch watch) => OverseerTurn.IsDue(watch.TurnOwed, turnInFlight: false, Tick, TimedTurnTick, Now, RealMinimumPassed);

        [Fact]
        public void AFailedTurnOwesTheEarlyTurnAgain()
        {
            var watch = new ChoiceWatch();
            watch.See(new[] { 1234 });

            watch.TurnTaken();
            Assert.False(watch.TurnOwed);
            watch.TurnFailed();

            Assert.True(watch.TurnOwed);
        }

        [Fact]
        public void AFailedTurnThatOwedNothingStillOwesNothing()
        {
            var watch = new ChoiceWatch();

            watch.TurnTaken();
            watch.TurnFailed();

            Assert.False(watch.TurnOwed);
        }

        [Fact]
        public void AChoiceThatArrivesDuringATurnIsStillOwedAfterTheAnswer()
        {
            var watch = new ChoiceWatch();
            watch.See(new[] { 1234 });
            watch.TurnTaken();

            watch.See(new[] { 1234, 5678 });

            Assert.True(watch.TurnOwed);
        }

        [Fact]
        public void ANewChoiceMakesATurnDueBeforeTheTimedTurn()
        {
            var watch = new ChoiceWatch();

            Assert.True(watch.See(new[] { 1234 }));
            Assert.True(Due(watch));
        }

        [Fact]
        public void WithNoChoicesTheOverseerWaitsForItsTimedTurn()
        {
            var watch = new ChoiceWatch();

            Assert.False(watch.See(Array.Empty<int>()));
            Assert.False(Due(watch));
        }

        [Fact]
        public void APostponedChoiceDoesNotWakeTheOverseerAgain()
        {
            var watch = new ChoiceWatch();
            watch.See(new[] { 1234 });
            watch.TurnTaken();

            Assert.False(watch.See(new[] { 1234 }));
            Assert.False(Due(watch));
        }

        [Fact]
        public void AnotherNewChoiceWakesTheOverseerAgain()
        {
            var watch = new ChoiceWatch();
            watch.See(new[] { 1234 });
            watch.TurnTaken();

            Assert.True(watch.See(new[] { 1234, 1240 }));
            Assert.True(Due(watch));
        }

        [Fact]
        public void WhenEveryChoiceIsGoneBeforeTheTurnNoTurnIsOwed()
        {
            var watch = new ChoiceWatch();
            watch.See(new[] { 1234 });

            Assert.False(watch.See(Array.Empty<int>()));
            Assert.False(Due(watch));
        }
    }
}
