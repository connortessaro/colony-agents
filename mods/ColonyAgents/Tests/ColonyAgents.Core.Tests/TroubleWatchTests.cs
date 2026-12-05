using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class TroubleWatchTests
    {
        private const int Tick = 1000;
        private const int TimedTurnTick = 8000;
        private const long Now = 50000;
        private const long RealMinimumPassed = 40000;
        private const long RealMinimumNotPassed = 55000;

        private static readonly ColonistTroubleFacts Anna = new ColonistTroubleFacts(1, "Anna") { Mood = 0.6, MinorBreakThreshold = 0.35 };
        private static readonly ColonistTroubleFacts Bob = new ColonistTroubleFacts(2, "Bob") { Mood = 0.6, MinorBreakThreshold = 0.35 };

        private static TroubleFacts Calm(params ColonistTroubleFacts[] colonists) => new TroubleFacts(0, colonists.Length == 0 ? new[] { Anna, Bob } : colonists);

        private static bool Due(TroubleWatch watch, bool turnInFlight = false, int tick = Tick, long nextTurnRealMilliseconds = RealMinimumPassed)
        {
            return OverseerTurn.IsDue(watch.TurnOwed, turnInFlight, tick, TimedTurnTick, Now, nextTurnRealMilliseconds);
        }

        [Fact]
        public void AFailedTurnOwesTheEarlyTurnAgain()
        {
            var watch = new TroubleWatch();
            watch.See(new[] { new Trouble("fire", "a fire in the kitchen") });

            watch.TurnTaken();
            Assert.False(watch.TurnOwed);
            watch.TurnFailed();

            Assert.True(watch.TurnOwed);
        }

        private static IReadOnlyList<string> See(TroubleWatch watch, TroubleFacts facts)
        {
            return watch.See(TroubleRules.Find(facts)).Select(trouble => trouble.Cause).ToList();
        }

        [Fact]
        public void WithNothingWrongTheOverseerWaitsForItsTimedTurn()
        {
            var watch = new TroubleWatch();

            Assert.Empty(See(watch, Calm()));
            Assert.False(Due(watch));
            Assert.True(Due(watch, tick: TimedTurnTick));
        }

        [Fact]
        public void HostilesArrivingMakeATurnDueBeforeTheTimedTurn()
        {
            var watch = new TroubleWatch();

            string cause = Assert.Single(See(watch, Calm() with { Hostiles = 2 }));
            Assert.Contains("2 hostile", cause);
            Assert.True(Due(watch));
        }

        [Fact]
        public void AnEarlyTurnStillWaitsForTheRealTimeMinimumAndForATurnInFlight()
        {
            var watch = new TroubleWatch();
            See(watch, Calm() with { Hostiles = 2 });

            Assert.False(Due(watch, nextTurnRealMilliseconds: RealMinimumNotPassed));
            Assert.False(Due(watch, turnInFlight: true));
            Assert.True(Due(watch));
        }

        [Fact]
        public void TheOverseerWakesOnlyOncePerRaid()
        {
            var watch = new TroubleWatch();
            See(watch, Calm() with { Hostiles = 2 });
            watch.TurnTaken();

            Assert.Empty(See(watch, Calm() with { Hostiles = 2 }));
            Assert.Empty(See(watch, Calm() with { Hostiles = 5 }));
            Assert.False(Due(watch));
        }

        [Fact]
        public void TroubleThatEndsBeforeTheTurnOwesNoTurn()
        {
            var watch = new TroubleWatch();
            See(watch, Calm() with { Hostiles = 2 });

            Assert.Empty(See(watch, Calm()));
            Assert.False(Due(watch));
        }

        [Fact]
        public void TheNextRaidWakesTheOverseerAgain()
        {
            var watch = new TroubleWatch();
            See(watch, Calm() with { Hostiles = 2 });
            watch.TurnTaken();
            See(watch, Calm());

            Assert.Single(See(watch, Calm() with { Hostiles = 1 }));
            Assert.True(Due(watch));
        }

        [Fact]
        public void ADownedColonistWakesTheOverseerOnceAndNamesThem()
        {
            var watch = new TroubleWatch();
            See(watch, Calm());

            string cause = Assert.Single(See(watch, Calm(Anna with { Downed = true }, Bob)));
            Assert.Contains("Anna", cause);
            Assert.Contains("downed", cause);
            Assert.True(Due(watch));
            watch.TurnTaken();
            Assert.Empty(See(watch, Calm(Anna with { Downed = true }, Bob)));
            Assert.False(Due(watch));
        }

        [Fact]
        public void ASecondColonistGoingDownWakesTheOverseerAgain()
        {
            var watch = new TroubleWatch();
            See(watch, Calm(Anna with { Downed = true }, Bob));
            watch.TurnTaken();

            string cause = Assert.Single(See(watch, Calm(Anna with { Downed = true }, Bob with { Downed = true })));
            Assert.Contains("Bob", cause);
        }

        [Fact]
        public void AFireInTheHomeAreaWakesTheOverseerAndGivesItsCell()
        {
            var watch = new TroubleWatch();

            string cause = Assert.Single(See(watch, Calm() with { HomeFires = new[] { new FireCell(31, 47), new FireCell(32, 47) } }));
            Assert.Contains("fire", cause);
            Assert.Contains("(31,47)", cause);
            watch.TurnTaken();
            Assert.Empty(See(watch, Calm() with { HomeFires = new[] { new FireCell(32, 47) } }));
        }

        [Fact]
        public void AStarvingColonistWakesTheOverseer()
        {
            var watch = new TroubleWatch();

            string cause = Assert.Single(See(watch, Calm(Anna, Bob with { Starving = true })));
            Assert.Contains("Bob", cause);
            Assert.Contains("starving", cause);
        }

        [Fact]
        public void AMentalBreakWakesTheOverseerAndNamesTheBreak()
        {
            var watch = new TroubleWatch();

            string cause = Assert.Single(See(watch, Calm(Anna with { MentalBreak = "wandering in a sad daze" }, Bob)));
            Assert.Contains("Anna", cause);
            Assert.Contains("wandering in a sad daze", cause);
        }

        [Fact]
        public void MoodCloseToTheMinorBreakThresholdWakesTheOverseerBeforeABreakCanStart()
        {
            var watch = new TroubleWatch();
            See(watch, Calm(Anna with { Mood = 0.45 }, Bob));

            string cause = Assert.Single(See(watch, Calm(Anna with { Mood = 0.38 }, Bob)));
            Assert.Contains("Anna", cause);
            Assert.Contains("38%", cause);
            Assert.Contains("35%", cause);
        }

        [Fact]
        public void MoodWobblingNearTheThresholdWakesTheOverseerOnlyOnce()
        {
            var watch = new TroubleWatch();
            See(watch, Calm(Anna with { Mood = 0.38 }, Bob));
            watch.TurnTaken();

            Assert.Empty(See(watch, Calm(Anna with { Mood = 0.41 }, Bob)));
            Assert.Empty(See(watch, Calm(Anna with { Mood = 0.39 }, Bob)));
            Assert.Empty(See(watch, Calm(Anna with { Mood = 0.30 }, Bob)));
            Assert.False(Due(watch));
        }

        [Fact]
        public void MoodThatRecoversWellAboveTheThresholdCanWakeTheOverseerAgainLater()
        {
            var watch = new TroubleWatch();
            See(watch, Calm(Anna with { Mood = 0.38 }, Bob));
            watch.TurnTaken();
            See(watch, Calm(Anna with { Mood = 0.60 }, Bob));

            Assert.Single(See(watch, Calm(Anna with { Mood = 0.38 }, Bob)));
        }

        [Fact]
        public void MoodFallingInsideTheRecoveryBandWithoutComingCloseDoesNotWake()
        {
            var watch = new TroubleWatch();

            Assert.Empty(See(watch, Calm(Anna with { Mood = 0.42 }, Bob)));
            Assert.False(Due(watch));
        }

        [Fact]
        public void TroublesBeginningTogetherAreAllNamed()
        {
            var watch = new TroubleWatch();

            IReadOnlyList<string> causes = See(watch, Calm(Anna with { Downed = true }, Bob with { Starving = true }) with { HomeFires = new[] { new FireCell(5, 6) } });

            Assert.Equal(3, causes.Count);
        }

        [Fact]
        public void TheOverseerSeesEveryTroubleStillGoingOn()
        {
            var watch = new TroubleWatch();
            See(watch, Calm(Anna with { Downed = true }, Bob));
            watch.TurnTaken();
            See(watch, Calm(Anna with { Downed = true }, Bob with { Starving = true }));

            string message = OverseerText.UserMessage(
                new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 0, 0) { Troubles = watch.Active },
                new OverseerMemory(Array.Empty<DecisionNote>()));

            foreach (Trouble trouble in watch.Active)
                Assert.Contains(trouble.Cause, message);
            Assert.Equal(2, watch.Active.Count);
        }
    }
}
