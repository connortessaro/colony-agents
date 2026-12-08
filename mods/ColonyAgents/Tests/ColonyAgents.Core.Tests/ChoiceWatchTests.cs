using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ChoiceWatchTests
    {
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
        public void ANewChoiceWakesTheOverseer()
        {
            var watch = new ChoiceWatch();

            Assert.True(watch.See(new[] { 1234 }));
            Assert.True(watch.OwedTurn.IsOwed);
        }

        [Fact]
        public void WithNoChoicesTheOverseerIsNotWoken()
        {
            var watch = new ChoiceWatch();

            Assert.False(watch.See(Array.Empty<int>()));
            Assert.False(watch.OwedTurn.IsOwed);
        }

        [Fact]
        public void APostponedChoiceDoesNotWakeTheOverseerAgain()
        {
            var watch = new ChoiceWatch();
            watch.See(new[] { 1234 });
            watch.OwedTurn.Taken();

            Assert.False(watch.See(new[] { 1234 }));
            Assert.False(watch.OwedTurn.IsOwed);
        }

        [Fact]
        public void AnotherNewChoiceWakesTheOverseerAgain()
        {
            var watch = new ChoiceWatch();
            watch.See(new[] { 1234 });
            watch.OwedTurn.Taken();

            Assert.True(watch.See(new[] { 1234, 1240 }));
            Assert.True(watch.OwedTurn.IsOwed);
        }

        [Fact]
        public void WhenEveryChoiceIsGoneBeforeTheTurnNoTurnIsOwed()
        {
            var watch = new ChoiceWatch();
            watch.See(new[] { 1234 });

            Assert.False(watch.See(Array.Empty<int>()));
            Assert.False(watch.OwedTurn.IsOwed);
        }
    }
}
