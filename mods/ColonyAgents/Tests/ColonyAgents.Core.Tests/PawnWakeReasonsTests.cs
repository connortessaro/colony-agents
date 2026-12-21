using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PawnWakeReasonsTests
    {
        private static readonly WakeFacts Calm = new WakeFacts(
            HealthPercent: 100,
            HostilesInSight: 0,
            ColonistsDowned: 0,
            ColonistDeaths: 0,
            ColonistsInMentalState: 0,
            WordsHeard: 0,
            StrongThoughts: Array.Empty<string>());

        [Fact]
        public void NothingChangedGivesNoReason()
        {
            Assert.Null(PawnWakeReasons.Between(Calm, Calm));
        }

        [Fact]
        public void EachBadChangeGivesAReason()
        {
            Assert.NotNull(PawnWakeReasons.Between(Calm, Calm with { HealthPercent = 92 }));
            Assert.NotNull(PawnWakeReasons.Between(Calm, Calm with { HostilesInSight = 1 }));
            Assert.NotNull(PawnWakeReasons.Between(Calm, Calm with { FiresInSight = 1 }));
            Assert.NotNull(PawnWakeReasons.Between(Calm, Calm with { FiresNearTheColony = 1 }));
            Assert.NotNull(PawnWakeReasons.Between(Calm, Calm with { ColonistsDowned = 1 }));
            Assert.NotNull(PawnWakeReasons.Between(Calm, Calm with { ColonistDeaths = 1 }));
            Assert.NotNull(PawnWakeReasons.Between(Calm, Calm with { ColonistsInMentalState = 1 }));
            Assert.NotNull(PawnWakeReasons.Between(Calm, Calm with { WordsHeard = 1 }));
            Assert.NotNull(PawnWakeReasons.Between(Calm, Calm with { StrongThoughts = new[] { "Ate without table" } }));
        }

        [Fact]
        public void ThingsGettingBetterGiveNoReason()
        {
            var troubled = new WakeFacts(70, 3, 1, 2, 1, 2, new[] { "Soaking wet" }) { FiresInSight = 3, FiresNearTheColony = 4 };

            Assert.Null(PawnWakeReasons.Between(troubled, troubled with { HealthPercent = 80, HostilesInSight = 1, ColonistsDowned = 0, ColonistsInMentalState = 0, WordsHeard = 0, StrongThoughts = Array.Empty<string>(), FiresInSight = 0, FiresNearTheColony = 1 }));
        }

        [Fact]
        public void AFireNearTheColonyGoingOutWakesTheColonist()
        {
            var burning = Calm with { FiresNearTheColony = 2 };

            Assert.Equal(PawnWakeReasons.FireNearTheColonyWentOut, PawnWakeReasons.Between(burning, Calm));
            Assert.Null(PawnWakeReasons.Between(Calm, Calm));
        }

        [Fact]
        public void AFireWakesOnlyWhenNoneBurnedInSightBefore()
        {
            var burning = Calm with { FiresInSight = 2 };

            Assert.Contains("fire", PawnWakeReasons.Between(Calm, burning));
            Assert.Null(PawnWakeReasons.Between(burning, burning with { FiresInSight = 9 }));
        }

        [Fact]
        public void AFireNearTheColonyWakesOnlyWhenNoneBurnedThereBefore()
        {
            var burning = Calm with { FiresNearTheColony = 3 };

            Assert.Contains("fire is burning near the colony", PawnWakeReasons.Between(Calm, burning));
            Assert.Null(PawnWakeReasons.Between(burning, burning with { FiresNearTheColony = 8 }));
        }

        [Fact]
        public void AStrongThoughtWakesOnlyWhenItIsNew()
        {
            var wet = Calm with { StrongThoughts = new[] { "Soaking wet" } };

            Assert.Null(PawnWakeReasons.Between(wet, wet));
            Assert.NotNull(PawnWakeReasons.Between(wet, wet with { StrongThoughts = new[] { "Soaking wet", "Ate a fine meal" } }));
        }

        [Fact]
        public void OnlyThoughtsOfTenOrMoreEitherWayAreStrong()
        {
            var thoughts = new[]
            {
                new ThoughtReading("Ate a fine meal", 10, 1),
                new ThoughtReading("Saw a corpse", -12, 1),
                new ThoughtReading("Soaking wet", -9, 1),
                new ThoughtReading("Nice room", 9, 1),
            };

            Assert.Equal(new[] { "Ate a fine meal", "Saw a corpse" }, PawnWakeReasons.StrongThoughts(thoughts));
        }

        [Fact]
        public void AnEarlyWakeWaitsForTheCallInFlight()
        {
            Assert.False(PawnWakeReasons.MayWakeEarly(callInFlight: true, nowMilliseconds: 50_000, lastEarlyWakeMilliseconds: null));
            Assert.True(PawnWakeReasons.MayWakeEarly(callInFlight: false, nowMilliseconds: 50_000, lastEarlyWakeMilliseconds: null));
        }

        [Fact]
        public void EarlyWakesAreAtLeastTwoRealSecondsApart()
        {
            Assert.False(PawnWakeReasons.MayWakeEarly(false, nowMilliseconds: 51_999, lastEarlyWakeMilliseconds: 50_000));
            Assert.True(PawnWakeReasons.MayWakeEarly(false, nowMilliseconds: 52_000, lastEarlyWakeMilliseconds: 50_000));
        }
    }
}
