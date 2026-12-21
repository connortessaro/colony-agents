using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class FightFireToolTests
    {
        [Fact]
        public void ABurningCellMakesAJobThatLeavesTheColonistUndrafted()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("fight_fire", "{\"x\":120,\"z\":130}"), ToolSets.Pawn, out ColonistAction? action, out string error), error);

            Assert.Equal(new FightFire(120, 130), action);
            Assert.True(action!.StartsJob);
            Assert.False(action.Drafts);
        }

        [Fact]
        public void TheCellNeedsWholeNumbers()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("fight_fire", "{\"x\":120}"), ToolSets.Pawn, out _, out string error));

            Assert.Contains("x and z", error);
        }

        [Fact]
        public void TheLineParsesBackToTheSameAction()
        {
            var fight = new FightFire(7, 249);

            Assert.True(ActionText.TryParse(fight.Line, out ColonistAction? parsed, out string error), error);
            Assert.Equal(fight, parsed);
        }
    }
}
