using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class MoveToolTests
    {
        private static readonly DefenderFacts Shad = new DefenderFacts("Shad", CanDoViolence: true, Downed: false, InMentalState: false, CanBeDrafted: true);

        [Fact]
        public void AToolCallSendsOneColonistToACell()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("move", @"{""colonist"":""Shad"",""x"":130,""z"":95}"), ToolSets.Overseer, out ColonistAction? action, out string error), error);
            Assert.Equal(new MoveColonist("Shad", 130, 95), action);
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameOrder()
        {
            Assert.True(ActionText.TryParse("move Shad 130 95", out ColonistAction? action, out string error), error);
            Assert.Equal(new MoveColonist("Shad", 130, 95), action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
        }

        [Fact]
        public void AMoveWithoutACellIsRefused()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("move", @"{""colonist"":""Shad""}"), ToolSets.Overseer, out _, out _));
        }

        [Fact]
        public void TheOverseerIsToldHowToFightWithCoverRescueAndTending()
        {
            Assert.Contains("cover", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("move", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("rescue", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("tend", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("sandbags", OverseerText.SystemFor(ToolSets.Overseer));
        }

        [Fact]
        public void AColonistWhoCannotFightCanStillBeMoved()
        {
            Assert.Null(MoveRules.WhyCannotMove(Shad with { CanDoViolence = false }));
        }

        [Fact]
        public void ADownedOrBrokenOrUndraftableColonistCannotBeMovedAndTheCauseIsNamed()
        {
            Assert.Contains("down", MoveRules.WhyCannotMove(Shad with { Downed = true }));
            Assert.Contains("mental break", MoveRules.WhyCannotMove(Shad with { InMentalState = true }));
            Assert.Contains("drafted", MoveRules.WhyCannotMove(Shad with { CanBeDrafted = false }));
        }

        [Fact]
        public void TheResultNamesTheCellAndTheCoverTheColonistGot()
        {
            Done done = Assert.IsType<Done>(MoveRules.Moved(new Placement("Shad", 131, 96, "sandbags", 55), 130, 95, hostilesOnMap: true));

            Assert.Contains("Shad", done.Description);
            Assert.Contains("(131,96)", done.Description);
            Assert.Contains("sandbags", done.Description);
            Assert.Contains("55%", done.Description);
        }

        [Fact]
        public void TheResultSaysWhenNoCoverWasNear()
        {
            Done done = Assert.IsType<Done>(MoveRules.Moved(new Placement("Shad", 130, 95, "", 0), 130, 95, hostilesOnMap: true));

            Assert.Contains("(130,95)", done.Description);
            Assert.Contains("no cover", done.Description);
        }

        [Fact]
        public void WithNoHostilesTheResultDoesNotTalkAboutCover()
        {
            Done done = Assert.IsType<Done>(MoveRules.Moved(new Placement("Shad", 130, 95, "", 0), 130, 95, hostilesOnMap: false));

            Assert.Contains("(130,95)", done.Description);
            Assert.DoesNotContain("cover", done.Description);
        }
    }
}
