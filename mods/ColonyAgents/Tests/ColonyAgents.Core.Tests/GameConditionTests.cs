using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class GameConditionTests
    {
        private const int Tick = 1000;
        private const int TimedTurnTick = 8000;
        private const long Now = 50000;
        private const long RealMinimumPassed = 40000;

        private static readonly ColonistTroubleFacts Anna = new ColonistTroubleFacts(1, "Anna") { Mood = 0.6, MinorBreakThreshold = 0.35 };

        private static readonly GameConditionReading ColdSnap = new GameConditionReading("ColdSnap", "Cold snap", HoursLeft: 70);
        private static readonly GameConditionReading SolarFlare = new GameConditionReading("SolarFlare", "Solar flare", HoursLeft: 5);
        private static readonly GameConditionReading Aurora = new GameConditionReading("Aurora", "Aurora", HoursLeft: 30) { Good = true };

        private static TroubleFacts With(params GameConditionReading[] conditions) => new TroubleFacts(0, new[] { Anna }) { Conditions = conditions };

        private static bool Due(TroubleWatch watch) => OverseerTurn.IsDue(watch.OwedTurn.IsOwed, turnInFlight: false, Tick, TimedTurnTick, Now, RealMinimumPassed);

        private static IReadOnlyList<string> See(TroubleWatch watch, TroubleFacts facts) => watch.See(TroubleRules.Find(facts)).Select(trouble => trouble.Cause).ToList();

        [Fact]
        public void AColdSnapStartingMakesATurnDueBeforeTheTimedTurn()
        {
            var watch = new TroubleWatch();

            string cause = Assert.Single(See(watch, With(ColdSnap)));
            Assert.Contains("Cold snap", cause);
            Assert.True(Due(watch));
        }

        [Fact]
        public void AConditionWakesTheOverseerOnlyWhenItBegins()
        {
            var watch = new TroubleWatch();
            See(watch, With(ColdSnap));
            watch.OwedTurn.Taken();

            Assert.Empty(See(watch, With(ColdSnap with { HoursLeft = 60 })));
            Assert.False(Due(watch));
            Assert.Single(watch.Active);
        }

        [Fact]
        public void ASecondConditionWakesTheOverseerAgain()
        {
            var watch = new TroubleWatch();
            See(watch, With(ColdSnap));
            watch.OwedTurn.Taken();

            string cause = Assert.Single(See(watch, With(ColdSnap, SolarFlare)));
            Assert.Contains("Solar flare", cause);
            Assert.True(Due(watch));
        }

        [Fact]
        public void AGoodConditionNeitherWakesTheOverseerNorShowsAsUrgent()
        {
            var watch = new TroubleWatch();

            Assert.Empty(See(watch, With(Aurora)));
            Assert.False(Due(watch));
            Assert.Empty(watch.Active);
        }

        [Fact]
        public void AnActiveConditionShowsUnderUrgentNowWithItsTimeLeft()
        {
            var watch = new TroubleWatch();
            See(watch, With(ColdSnap, SolarFlare));

            string section = TroubleRules.Section(watch.Active);

            Assert.Contains("Cold snap", section);
            Assert.Contains("2 days", section);
            Assert.Contains("Solar flare", section);
            Assert.Contains("5 hours", section);
        }

        [Theory]
        [InlineData(70, "2 days")]
        [InlineData(30, "1 day")]
        [InlineData(5, "5 hours")]
        [InlineData(1, "1 hour")]
        [InlineData(0, "less than 1 hour")]
        public void TimeLeftIsGivenInDaysOrHours(int hoursLeft, string expected)
        {
            Assert.Contains(expected, GameConditionText.Cause(ColdSnap with { HoursLeft = hoursLeft }));
        }

        [Fact]
        public void APermanentConditionSaysItDoesNotEnd()
        {
            Assert.Contains("permanent", GameConditionText.Cause(ColdSnap with { HoursLeft = null }));
        }

        [Theory]
        [InlineData("ColdSnap", "heater")]
        [InlineData("ColdSnap", "warm clothes")]
        [InlineData("ColdSnap", "indoors")]
        [InlineData("HeatWave", "cooler")]
        [InlineData("ToxicFallout", "indoors")]
        [InlineData("SolarFlare", "power is out")]
        [InlineData("SolarFlare", "nothing to fix")]
        [InlineData("PsychicDrone", "mood")]
        public void ACommonConditionCarriesAHintTheOverseerCanActOn(string defName, string fact)
        {
            Assert.Contains(fact, GameConditionText.Cause(new GameConditionReading(defName, "Some condition", HoursLeft: 10)));
        }

        [Fact]
        public void AnUnknownConditionStillShowsItsNameAndTimeLeft()
        {
            string cause = GameConditionText.Cause(new GameConditionReading("SomeModCondition", "Strange fog", HoursLeft: 10));

            Assert.Contains("Strange fog", cause);
            Assert.Contains("10 hours", cause);
        }
    }
}
