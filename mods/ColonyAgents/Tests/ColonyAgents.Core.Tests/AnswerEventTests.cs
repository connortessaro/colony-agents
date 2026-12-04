using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class AnswerEventTests
    {
        private static readonly OpenEvent GregJoins = new OpenEvent(
            1234,
            "Greg wants to join",
            "Greg asks to join.",
            new[] { new EventOption("Accept"), new EventOption("Reject"), new EventOption("Postpone") },
            HoursLeft: 23);

        private static readonly OpenEvent[] Open = { GregJoins };

        [Fact]
        public void AnswerEventNamesAnEventNumberAndAnOption()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("answer_event", @"{""event"":1234,""option"":""Accept""}"), ToolSets.Overseer, out ColonistAction? action, out _));
            Assert.Equal(new AnswerEvent(1234, "Accept"), action);
            Assert.False(ToolCallAction.TryMake(new ToolCall("answer_event", @"{""event"":1234}"), ToolSets.Overseer, out _, out string error));
            Assert.Contains("option", error);
        }

        [Fact]
        public void TheHotkeyLineReadsTheEventNumberThenTheOption()
        {
            Assert.True(ActionText.TryParse("answer_event 1234 Accept", out ColonistAction? action, out _));
            Assert.Equal(new AnswerEvent(1234, "Accept"), action);
        }

        [Fact]
        public void AnOptionIsMatchedByItsButtonTextIgnoringCase()
        {
            OptionPicked picked = Assert.IsType<OptionPicked>(EventAnswers.Pick(Open, 1234, " reject "));

            Assert.Equal(GregJoins, picked.Event);
            Assert.Equal(1, picked.Index);
        }

        [Fact]
        public void AnUnknownEventIsRefusedAndTheOpenEventsAreNamed()
        {
            OptionRefused refused = Assert.IsType<OptionRefused>(EventAnswers.Pick(Open, 99, "Accept"));

            Assert.Contains("99", refused.Reason);
            Assert.Contains("1234", refused.Reason);
        }

        [Fact]
        public void WithNoOpenEventsTheRefusalSaysThereAreNone()
        {
            OptionRefused refused = Assert.IsType<OptionRefused>(EventAnswers.Pick(Array.Empty<OpenEvent>(), 1234, "Accept"));

            Assert.Contains("no open event", refused.Reason);
        }

        [Fact]
        public void AnUnknownOptionIsRefusedAndTheOptionsAreListed()
        {
            OptionRefused refused = Assert.IsType<OptionRefused>(EventAnswers.Pick(Open, 1234, "Welcome"));

            Assert.Contains("Welcome", refused.Reason);
            Assert.Contains("Accept", refused.Reason);
            Assert.Contains("Reject", refused.Reason);
            Assert.Contains("Postpone", refused.Reason);
        }

        [Fact]
        public void AnOptionTheGameDisabledIsRefusedWithTheGamesReason()
        {
            OpenEvent ransom = GregJoins with { Options = new[] { new EventOption("Pay") { Disabled = true, DisabledReason = "needs 400 silver near a launch spot" }, new EventOption("Reject") } };

            OptionRefused refused = Assert.IsType<OptionRefused>(EventAnswers.Pick(new[] { ransom }, 1234, "pay"));

            Assert.Contains("Pay", refused.Reason);
            Assert.Contains("needs 400 silver near a launch spot", refused.Reason);
        }

        [Fact]
        public void ADisabledOptionWithoutAReasonIsStillRefused()
        {
            OpenEvent visitors = GregJoins with { Options = new[] { new EventOption("Accept") { Disabled = true }, new EventOption("Reject") } };

            Assert.IsType<OptionRefused>(EventAnswers.Pick(new[] { visitors }, 1234, "Accept"));
        }

        [Fact]
        public void TheResultSaysWhichOptionWasChosenAndWhetherTheEventIsStillOpen()
        {
            var accepted = new OptionPicked(GregJoins, 0);
            var postponed = new OptionPicked(GregJoins, 2);

            Done closed = Assert.IsType<Done>(EventAnswers.Answered(accepted, stillOpen: false));
            Done open = Assert.IsType<Done>(EventAnswers.Answered(postponed, stillOpen: true));

            Assert.Contains("Accept", closed.Description);
            Assert.Contains("Greg wants to join", closed.Description);
            Assert.DoesNotContain("open", closed.Description);
            Assert.Contains("Postpone", open.Description);
            Assert.Contains("open", open.Description);
        }
    }
}
