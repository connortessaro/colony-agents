using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class MoodTextTests
    {
        private static readonly ThoughtReading[] ManyThoughts =
        {
            new ThoughtReading("ugly environment", -5, 1),
            new ThoughtReading("sleeping in the cold", -4, 1),
            new ThoughtReading("ate without table", -3, 2),
            new ThoughtReading("disturbed sleep", -1, 1),
            new ThoughtReading("music", 0, 1),
            new ThoughtReading("ate a fine meal", 5, 1),
            new ThoughtReading("impressive bedroom", 3, 1),
        };

        private static ColonistMood Colonist(string name, double mood) => new ColonistMood(name, mood, MinorBreak: 0.35, MajorBreak: 0.20, ExtremeBreak: 0.05)
        {
            Thoughts = ManyThoughts,
        };

        private static string Section(params ColonistMood[] colonists) => MoodText.Section(new MoodFacts(colonists, Array.Empty<RecreationSource>()));

        private static string LineFor(string section, string text) => section.Split('\n').Single(line => line.Contains(text));

        [Fact]
        public void EachColonistShowsMoodAndTheThreeBreakThresholds()
        {
            string line = LineFor(Section(Colonist("Ana", 0.62)), "Ana");

            Assert.Contains("62%", line);
            Assert.Contains("35%", line);
            Assert.Contains("20%", line);
            Assert.Contains("5%", line);
        }

        [Fact]
        public void AContentColonistShowsOnlyTheThoughtsThatWeighMostGoodAndBad()
        {
            string line = LineFor(Section(Colonist("Ana", 0.62)), "Ana");

            Assert.Contains("ugly environment -5", line);
            Assert.Contains("sleeping in the cold -4", line);
            Assert.Contains("ate without table -3", line);
            Assert.Contains("ate a fine meal +5", line);
            Assert.DoesNotContain("disturbed sleep", line);
            Assert.DoesNotContain("impressive bedroom", line);
        }

        [Theory]
        [InlineData(0.40)]
        [InlineData(0.30)]
        public void AColonistNearOrBelowTheMinorBreakShowsEveryThoughtThatMovesMood(double mood)
        {
            string line = LineFor(Section(Colonist("Bo", mood)), "Bo");

            foreach (ThoughtReading thought in ManyThoughts.Where(thought => thought.MoodOffset != 0))
                Assert.Contains(thought.Label, line);
            Assert.DoesNotContain("music", line);
        }

        [Fact]
        public void AStackedThoughtSaysHowManyTimesItCounts()
        {
            string line = LineFor(Section(Colonist("Bo", 0.30)), "Bo");

            Assert.Contains("ate without table -3 (x2)", line);
        }

        [Fact]
        public void LowRecreationShowsItsLevelAndTheKindsTheColonistIsBoredOf()
        {
            ColonistMood bored = Colonist("Bo", 0.62) with { Recreation = 0.12, BoredOf = new[] { "dexterity", "social" } };

            string line = LineFor(Section(bored), "Bo");

            Assert.Contains("12%", line);
            Assert.Contains("dexterity", line);
            Assert.Contains("social", line);
        }

        [Fact]
        public void RecreationThatIsNotLowIsLeftOut()
        {
            ColonistMood content = Colonist("Bo", 0.62) with { Recreation = 0.64, BoredOf = new[] { "dexterity" } };

            string line = LineFor(Section(content), "Bo");

            Assert.DoesNotContain("64%", line);
            Assert.DoesNotContain("dexterity", line);
        }

        [Fact]
        public void RecreationSourcesAreCountedWithTheKindOfRecreationTheyGive()
        {
            var sources = new[]
            {
                new RecreationSource("horseshoes pin", "dexterity"),
                new RecreationSource("horseshoes pin", "dexterity"),
                new RecreationSource("chess table", "cerebral"),
            };

            string section = MoodText.Section(new MoodFacts(new[] { Colonist("Ana", 0.62) }, sources));

            string horseshoes = LineFor(section, "horseshoes pin");
            Assert.Contains("x2", horseshoes);
            Assert.Contains("dexterity", horseshoes);
            Assert.Contains("chess table", horseshoes);
            Assert.Contains("cerebral", horseshoes);
        }

        [Fact]
        public void AColonyWithoutRecreationSourcesIsToldSo()
        {
            string last = Section(Colonist("Ana", 0.62)).Split('\n').Last();

            Assert.Contains("none", last);
        }

        [Fact]
        public void ItemsWaitingToBeInstalledAreCountedAndNameTheInstallTool()
        {
            var facts = new MoodFacts(new[] { Colonist("Ana", 0.62) }, Array.Empty<RecreationSource>())
            {
                WaitingToInstall = new[] { "small sculpture", "small sculpture", "chess table" },
            };

            string line = LineFor(MoodText.Section(facts), "small sculpture");

            Assert.Contains("x2", line);
            Assert.Contains("chess table", line);
            Assert.Contains("install", line);
        }

        [Fact]
        public void TheOverseerMessageCarriesTheMoods()
        {
            var facts = new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 0, 0)
            {
                Moods = new MoodFacts(new[] { Colonist("Ana", 0.62) }, Array.Empty<RecreationSource>()),
            };

            string message = OverseerText.UserMessage(facts, new OverseerMemory(Array.Empty<DecisionNote>()));

            Assert.Contains("ugly environment -5", LineFor(message, "Ana"));
        }

        [Fact]
        public void TheOverseerIsToldToFixTheThoughtsBehindALowMoodBeforeSchedulingRecreation()
        {
            Assert.Contains(MoodText.Header, OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("chairs", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("install", OverseerText.SystemFor(ToolSets.Overseer));
        }
    }
}
