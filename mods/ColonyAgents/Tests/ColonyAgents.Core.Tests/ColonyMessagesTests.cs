using System;
using System.Linq;
using System.Text.Json;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ColonyMessagesTests
    {
        private const int Hour = MessagesToOverseer.TicksPerHour;
        private static readonly string[] Colonists = { "Anna", "Shad", "Stanley" };

        [Fact]
        public void TellNamesOneColonistOrEveryoneAndTheText()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("tell", @"{""thought"":""t"",""to"":""Anna"",""text"":""we build a freezer today""}"), ToolSets.Overseer, out ColonistAction? one, out string error), error);
            Assert.Equal(new TellColonists("Anna", "we build a freezer today"), one);
            Assert.True(ToolCallAction.TryMake(new ToolCall("tell", @"{""thought"":""t"",""to"":""everyone"",""text"":""stay inside""}"), ToolSets.Overseer, out ColonistAction? all, out error), error);
            Assert.Equal(new TellColonists("everyone", "stay inside"), all);
            Assert.False(ToolCallAction.TryMake(new ToolCall("tell", @"{""thought"":""t"",""to"":""Anna""}"), ToolSets.Overseer, out _, out _));
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameTell()
        {
            Assert.True(ActionText.TryParse("tell everyone we build a freezer today", out ColonistAction? action, out string error), error);
            Assert.Equal(new TellColonists("everyone", "we build a freezer today"), action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
        }

        [Theory]
        [InlineData("everyone")]
        [InlineData("Everyone")]
        [InlineData("all")]
        public void TellingEveryoneReachesEveryColonist(string to)
        {
            Assert.True(TellRules.TryHearers(to, Colonists, out var hearers, out string refusal), refusal);
            Assert.Equal(Colonists, hearers);
        }

        [Fact]
        public void TellingOneColonistReachesOnlyThem()
        {
            Assert.True(TellRules.TryHearers("anna", Colonists, out var hearers, out string refusal), refusal);
            Assert.Equal(new[] { "Anna" }, hearers);
        }

        [Fact]
        public void TellingSomeoneWhoIsNotAColonistIsRefusedAndListsTheColonists()
        {
            Assert.False(TellRules.TryHearers("Bob", Colonists, out _, out string refusal));
            Assert.Contains("Bob", refusal);
            Assert.All(Colonists, name => Assert.Contains(name, refusal));
        }

        [Fact]
        public void TheToldResultNamesEveryHearer()
        {
            string told = TellRules.Told(new[] { "Anna", "Shad" });

            Assert.Contains("Anna", told);
            Assert.Contains("Shad", told);
        }

        [Fact]
        public void AHearerDropsARepeatOfTheSameTextFromTheSameSpeaker()
        {
            var heard = new HeardWords();
            heard.Add(TellRules.OverseerSpeaker, "build beds");
            heard.Add(TellRules.OverseerSpeaker, "build beds");
            heard.Add("Anna", "build beds");

            Assert.Equal(2, heard.Count);
        }

        [Fact]
        public void TellOverseerTakesTextAndMayBeUrgent()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("tell_overseer", @"{""thought"":""t"",""text"":""I am freezing in my room""}"), ToolSets.Pawn, out ColonistAction? calm, out string error), error);
            Assert.Equal(new TellOverseer("I am freezing in my room", false), calm);
            Assert.True(ToolCallAction.TryMake(new ToolCall("tell_overseer", @"{""thought"":""t"",""text"":""Shad is bleeding out"",""urgent"":true}"), ToolSets.Pawn, out ColonistAction? urgent, out error), error);
            Assert.Equal(new TellOverseer("Shad is bleeding out", true), urgent);
            Assert.False(ToolCallAction.TryMake(new ToolCall("tell_overseer", @"{""thought"":""t""}"), ToolSets.Pawn, out _, out _));
        }

        [Theory]
        [InlineData("tell_overseer I want to do research", "I want to do research", false)]
        [InlineData("tell_overseer urgent Shad is bleeding out", "Shad is bleeding out", true)]
        public void TheHotkeyLineReadsTheSameTellOverseer(string line, string text, bool urgent)
        {
            Assert.True(ActionText.TryParse(line, out ColonistAction? action, out string error), error);
            Assert.Equal(new TellOverseer(text, urgent), action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
        }

        [Fact]
        public void TheOverseerSeesEachMessageWithTheColonistAndHowManyHoursAgo()
        {
            var messages = new MessagesToOverseer();
            messages.Add("Anna", "I am freezing in my room", false, 10 * Hour);
            messages.Add("Shad", "I want to do research", false, 12 * Hour);

            string[] lines = MessagesToOverseer.Section(messages.Recent(13 * Hour)).Split('\n');

            Assert.Single(lines, line => line.Contains("Anna") && line.Contains("I am freezing in my room") && line.Contains("3 hours"));
            Assert.Single(lines, line => line.Contains("Shad") && line.Contains("I want to do research") && line.Contains("1 hour"));
        }

        [Fact]
        public void WithNoRecentMessageTheSectionIsEmpty()
        {
            var messages = new MessagesToOverseer();
            Assert.Equal("", MessagesToOverseer.Section(messages.Recent(0)));

            messages.Add("Anna", "I am cold", false, 0);
            Assert.Empty(messages.Recent(MessagesToOverseer.ShownForTicks));
        }

        [Fact]
        public void TheOverseerKeepsTheLastFiveMessagesAndCutsLongText()
        {
            var messages = new MessagesToOverseer();
            for (int number = 1; number <= 7; number++)
                messages.Add("Anna", "message " + number, false, number);
            messages.Add("Shad", new string('a', 500), false, 8);

            var recent = messages.Recent(10);

            Assert.Equal(MessagesToOverseer.MostKept, recent.Count);
            Assert.DoesNotContain(recent, message => message.Text == "message 3");
            Assert.Equal(SpeechRules.MostCharacters, recent[^1].Text.Length);
        }

        [Fact]
        public void ARepeatOfTheSameTextFromTheSameColonistIsRefusedAndNotKept()
        {
            var messages = new MessagesToOverseer();
            messages.Add("Anna", "I am cold", false, 0);

            Assert.IsType<Refused>(messages.Add("Anna", "I am cold", false, Hour));
            Assert.IsType<Done>(messages.Add("Shad", "I am cold", false, Hour));
            Assert.Equal(2, messages.Recent(2 * Hour).Count);
        }

        [Fact]
        public void AMessageThatIsNotUrgentDoesNotWakeTheOverseer()
        {
            var messages = new MessagesToOverseer();
            messages.Add("Anna", "I want to do research", false, 0);

            Assert.False(messages.TurnOwed);
        }

        [Fact]
        public void AnUrgentMessageWakesTheOverseerAtMostOnceAnHour()
        {
            var messages = new MessagesToOverseer();

            Done first = Assert.IsType<Done>(messages.Add("Anna", "Shad is bleeding out", true, 0));
            Assert.True(messages.TurnOwed);
            messages.TurnTaken();
            Assert.False(messages.TurnOwed);

            Done tooSoon = Assert.IsType<Done>(messages.Add("Shad", "I am bleeding out", true, Hour - 1));
            Assert.False(messages.TurnOwed);
            Assert.NotEqual(first.Description, tooSoon.Description);

            messages.Add("Stanley", "fire in the kitchen", true, Hour);
            Assert.True(messages.TurnOwed);
        }

        [Fact]
        public void AnUrgentMessageIsOwedAgainWhenTheTurnFails()
        {
            var messages = new MessagesToOverseer();
            messages.Add("Anna", "Shad is bleeding out", true, 0);

            messages.TurnTaken();
            messages.TurnFailed();

            Assert.True(messages.TurnOwed);
        }

        [Fact]
        public void EachMessageIsALogLineWithWhoSpokeWhoHeardAndTheText()
        {
            string line = MindLogLine.Message(4200, "Overseer", "everyone", "we build a freezer today");

            JsonElement parsed = JsonDocument.Parse(line).RootElement;
            Assert.Equal(4200, parsed.GetProperty("tick").GetInt32());
            Assert.Equal("message", parsed.GetProperty("kind").GetString());
            Assert.Equal("Overseer", parsed.GetProperty("from").GetString());
            Assert.Equal("everyone", parsed.GetProperty("to").GetString());
            Assert.Equal("we build a freezer today", parsed.GetProperty("text").GetString());
        }

        [Fact]
        public void TheOverseerSystemNamesTellAndTheColonistMessages()
        {
            Assert.Contains("tell", OverseerText.System.Split(' ', ',', '.', ':', ';'));
            Assert.Contains(MessagesToOverseer.Header.TrimEnd(':'), OverseerText.System);
        }

        [Fact]
        public void TheColonistSystemNamesTellOverseer()
        {
            Assert.Contains("tell_overseer", Prompts.ColonistSystem);
        }

        [Fact]
        public void TheColonistMessagesSitInTheOverseerMessage()
        {
            var messages = new MessagesToOverseer();
            messages.Add("Anna", "I am freezing in my room", false, 0);
            var facts = new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 0, 0);

            string message = OverseerText.UserMessage(facts, new OverseerMemory(Array.Empty<DecisionNote>()) { FromColonists = messages.Recent(Hour) });

            Assert.Single(message.Split('\n'), line => line.Contains("Anna") && line.Contains("I am freezing in my room"));
            Assert.DoesNotContain(MessagesToOverseer.Header, OverseerText.UserMessage(facts, new OverseerMemory(Array.Empty<DecisionNote>())));
        }
    }
}
