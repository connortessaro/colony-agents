using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PerceptionTextTests
    {
        private static string[] Lines(string text)
        {
            return text.Replace("\r", "").TrimEnd('\n').Split('\n');
        }

        private static ColonistFacts Snorton(params NeedReading[] needs)
        {
            return new ColonistFacts("Snorton", 16, 59, 95, "hauling steel", needs);
        }

        [Fact]
        public void FirstLineNamesTheColonistWithAgeAndCell()
        {
            string[] lines = Lines(PerceptionText.Format(Snorton()));

            Assert.Equal("You are Snorton, age 16, standing at cell (59,95).", lines[0]);
        }

        [Fact]
        public void SecondLineSaysWhatTheColonistIsDoing()
        {
            string[] lines = Lines(PerceptionText.Format(Snorton()));

            Assert.Equal("You are now: hauling steel", lines[1]);
        }

        [Fact]
        public void EveryNeedIsListedWithItsPercentInTheGivenOrder()
        {
            string[] lines = Lines(PerceptionText.Format(Snorton(
                new NeedReading("Mood", 30),
                new NeedReading("Food", 85),
                new NeedReading("Rest", 7))));

            Assert.Equal(new[] { "Needs:", "  Mood 30%", "  Food 85%", "  Rest 7%" }, lines[2..]);
        }

        [Fact]
        public void ColonistWithNoNeedsGetsAnEmptyNeedsSection()
        {
            string[] lines = Lines(PerceptionText.Format(Snorton(Array.Empty<NeedReading>())));

            Assert.Equal(new[]
            {
                "You are Snorton, age 16, standing at cell (59,95).",
                "You are now: hauling steel",
                "Needs:",
            }, lines);
        }
    }
}
