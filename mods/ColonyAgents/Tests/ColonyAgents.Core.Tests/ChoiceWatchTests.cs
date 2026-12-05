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

        private static bool Due(ChoiceWatch watch) => OverseerTurn.IsDue(watch.OwedTurn.IsOwed, turnInFlight: false, Tick, TimedTurnTick, Now, RealMinimumPassed);

        [Fact]
        public void AChoiceThatArrivesDuringATurnIsStillOwedAfterTheAnswer()
        {
            var watch = new ChoiceWatch();
            watch.See(new[] { 1234 });
            watch.OwedTurn.Taken();

            watch.See(new[] { 1234, 5678 });

            Assert.True(watch.OwedTurn.IsOwed);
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
            watch.OwedTurn.Taken();

            Assert.False(watch.See(new[] { 1234 }));
            Assert.False(Due(watch));
        }

        [Fact]
        public void AnotherNewChoiceWakesTheOverseerAgain()
        {
            var watch = new ChoiceWatch();
            watch.See(new[] { 1234 });
            watch.OwedTurn.Taken();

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
