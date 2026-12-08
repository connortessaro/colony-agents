using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class EventsTextTests
    {
        private static readonly OpenEvent GregJoins = new OpenEvent(
            1234,
            "Greg wants to join",
            "Greg, a 34-year-old farmer, is walking toward the colony and asks to join.",
            new[] { new EventOption("Accept"), new EventOption("Reject"), new EventOption("Postpone") },
            HoursLeft: 23);

        private static string Section(OpenEvent[] events, RecentLetter[]? recent = null) => EventsText.Section(events, recent ?? Array.Empty<RecentLetter>());

        private static string EventLine(string section, int number) => section.Split('\n').Single(line => line.Contains("#" + number));

        [Fact]
        public void AnOpenEventShowsItsNumberTitleTextOptionsAndTimeLeft()
        {
            string line = EventLine(Section(new[] { GregJoins }), 1234);

            Assert.Contains("Greg wants to join", line);
            Assert.Contains("34-year-old farmer", line);
            Assert.Contains("Accept", line);
            Assert.Contains("Reject", line);
            Assert.Contains("Postpone", line);
            Assert.Contains("23 hours", line);
        }

        [Fact]
        public void AnEventWithoutATimeoutDoesNotSayItExpires()
        {
            string line = EventLine(Section(new[] { GregJoins with { HoursLeft = null } }), 1234);

            Assert.DoesNotContain("expire", line);
            Assert.DoesNotContain("hour", line);
        }

        [Fact]
        public void ADisabledOptionIsMarkedWithTheGamesReason()
        {
            OpenEvent ransom = GregJoins with { Options = new[] { new EventOption("Pay") { Disabled = true, DisabledReason = "needs 400 silver near a launch spot" }, new EventOption("Reject") } };

            string line = EventLine(Section(new[] { ransom }), 1234);

            Assert.Contains("needs 400 silver near a launch spot", line);
        }

        [Fact]
        public void NoOpenEventsSaysNone()
        {
            Assert.Contains("none", Section(Array.Empty<OpenEvent>()));
        }

        [Fact]
        public void LongLetterTextIsCutToAShortForm()
        {
            string longText = string.Join(" ", Enumerable.Repeat("word", 400));

            string shortText = EventsText.ShortText(longText);

            Assert.True(shortText.Length <= EventsText.MostTextCharacters, shortText.Length + " characters");
            Assert.StartsWith("word word", shortText);
        }

        [Fact]
        public void LetterTextLosesItsLineBreaksSoEachEventStaysOnOneLine()
        {
            Assert.Equal("Greg asks to join. Best skill: Plants 8", EventsText.ShortText("Greg asks to join.\n\n  Best skill: Plants 8\n"));
        }

        [Fact]
        public void RecentLettersShowTheirTitlesAndHowLongAgoTheyCame()
        {
            var recent = new[] { new RecentLetter("Raid: pirates", HoursAgo: 3), new RecentLetter("Flu", HoursAgo: 50) };

            string section = Section(Array.Empty<OpenEvent>(), recent);

            string raidLine = section.Split('\n').Single(line => line.Contains("Raid: pirates"));
            Assert.Contains("3 hours", raidLine);
            Assert.Contains("Flu", raidLine);
            Assert.Contains("2 days", raidLine);
        }

        [Fact]
        public void OnlyTheNewestRecentLettersAreShown()
        {
            RecentLetter[] recent = Enumerable.Range(1, EventsText.MostRecentLetters + 2).Select(index => new RecentLetter("letter " + index, HoursAgo: 1)).ToArray();

            string section = Section(Array.Empty<OpenEvent>(), recent);

            Assert.DoesNotContain("letter 1", section);
            Assert.DoesNotContain("letter 2", section);
            Assert.Contains("letter 3", section);
            Assert.Contains("letter " + (EventsText.MostRecentLetters + 2), section);
        }

        [Fact]
        public void TheOverseerMessageCarriesTheEventsSection()
        {
            var facts = new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 120, 110)
            {
                Events = new[] { GregJoins },
                RecentLetters = new[] { new RecentLetter("Raid: pirates", HoursAgo: 3) },
            };

            string message = OverseerText.UserMessage(facts, new OverseerMemory(Array.Empty<DecisionNote>()));

            Assert.Contains("#1234", message);
            Assert.Contains("Raid: pirates", message);
        }

        [Fact]
        public void TheOverseerIsToldToAnswerEventsAndWhatAJoinerMeans()
        {
            Assert.Contains("answer_event", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("join", OverseerText.SystemFor(ToolSets.Overseer));
        }
    }
}
