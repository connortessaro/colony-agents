using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class OverseerWakesTests
    {
        private static readonly IReadOnlyDictionary<string, Action<OverseerWakes>> EachWake = new Dictionary<string, Action<OverseerWakes>>
        {
            ["Play pressed"] = wakes => wakes.PlayPressed.Owe(),
            ["trouble began"] = wakes => wakes.Trouble.See(new[] { new Trouble("fire", "a fire in the kitchen") }),
            ["an event waits"] = wakes => wakes.Choices.See(new[] { 1234 }),
            ["an urgent message"] = wakes => wakes.Messages.Add("Anna", "Shad is bleeding out", true, 0),
        };

        public static IEnumerable<object[]> WakeNames => EachWake.Keys.Select(name => new object[] { name });

        private static OverseerWakes Woken(string wake)
        {
            var wakes = new OverseerWakes();
            EachWake[wake](wakes);
            return wakes;
        }

        [Fact]
        public void WithNothingOwedNoWakeIsDue()
        {
            Assert.False(new OverseerWakes().AnyOwed);
        }

        [Theory]
        [MemberData(nameof(WakeNames))]
        public void EachWakeOwesATurnUntilATurnIsTaken(string wake)
        {
            OverseerWakes wakes = Woken(wake);
            Assert.True(wakes.AnyOwed);

            wakes.Taken();

            Assert.False(wakes.AnyOwed);
        }

        [Theory]
        [MemberData(nameof(WakeNames))]
        public void AFailedTurnOwesEachWakeAgain(string wake)
        {
            OverseerWakes wakes = Woken(wake);
            string reason = wakes.Reason;

            wakes.Taken();
            wakes.Failed();

            Assert.True(wakes.AnyOwed);
            Assert.Equal(reason, wakes.Reason);
        }

        [Fact]
        public void AFailedTurnThatOwedNothingStillOwesNothing()
        {
            var wakes = new OverseerWakes();

            wakes.Taken();
            wakes.Failed();

            Assert.False(wakes.AnyOwed);
        }

        [Fact]
        public void EachWakeGivesItsOwnReasonAndATimedTurnGivesAnother()
        {
            var reasons = EachWake.Keys.Select(wake => Woken(wake).Reason).Append(new OverseerWakes().Reason).ToList();

            Assert.Equal(reasons.Count, reasons.Distinct().Count());
        }
    }
}
