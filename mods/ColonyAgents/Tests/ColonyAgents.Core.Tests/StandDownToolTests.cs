using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class StandDownToolTests
    {
        [Fact]
        public void WithNoColonistStandDownUndraftsEveryoneIDrafted()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("stand_down", "{}"), ToolSets.Overseer, out ColonistAction? action, out string error), error);
            Assert.Equal(new StandDown(""), action);
        }

        [Fact]
        public void WithAColonistStandDownUndraftsOnlyThem()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("stand_down", @"{""colonist"":""Shad""}"), ToolSets.Overseer, out ColonistAction? action, out string error), error);
            Assert.Equal(new StandDown("Shad"), action);
        }

        [Theory]
        [InlineData("stand_down", "")]
        [InlineData("stand_down Shad", "Shad")]
        public void TheHotkeyLineReadsTheSameOrder(string line, string colonist)
        {
            Assert.True(ActionText.TryParse(line, out ColonistAction? action, out string error), error);
            Assert.Equal(new StandDown(colonist), action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
        }

        [Fact]
        public void UndraftingOneColonistNamesThem()
        {
            Done done = Assert.IsType<Done>(MoveRules.Undrafted("Shad"));

            Assert.Contains("Shad", done.Description);
        }

        [Fact]
        public void AColonistWhoIsNotDraftedIsRefusedWithTheCause()
        {
            Refused refused = Assert.IsType<Refused>(MoveRules.NotDrafted("Shad"));

            Assert.Contains("Shad", refused.Reason);
            Assert.Contains("not drafted", refused.Reason);
        }
    }
}
