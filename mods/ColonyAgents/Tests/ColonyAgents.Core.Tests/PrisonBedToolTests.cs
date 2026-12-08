using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PrisonBedToolTests
    {
        [Fact]
        public void AToolCallMarksTheBedAtACellForPrisonersOrForColonists()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("prison_bed", @"{""x"":40,""z"":22,""for"":""prisoners""}"), ToolSets.Overseer, out ColonistAction? prisoners, out _));
            Assert.Equal(new MarkPrisonBed(40, 22, true), prisoners);
            Assert.True(ToolCallAction.TryMake(new ToolCall("prison_bed", @"{""x"":40,""z"":22,""for"":""colonists""}"), ToolSets.Overseer, out ColonistAction? colonists, out _));
            Assert.Equal(new MarkPrisonBed(40, 22, false), colonists);
        }

        [Fact]
        public void AnyoneElseIsRefused()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("prison_bed", @"{""x"":40,""z"":22,""for"":""guests""}"), ToolSets.Overseer, out _, out string error));
            Assert.Contains("prisoners", error);
            Assert.Contains("colonists", error);
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameOrder()
        {
            Assert.True(ActionText.TryParse("prison_bed 40 22 prisoners", out ColonistAction? action, out _));
            Assert.Equal(new MarkPrisonBed(40, 22, true), action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
        }

        [Fact]
        public void AMarkedBedSaysWhoLostItAndWhetherItsRoomHoldsPrisoners()
        {
            Done open = PrisonRules.BedMarked("the bed at (40,22)", true, new[] { "Anna" }, closedRoom: false);
            Done closed = PrisonRules.BedMarked("the bed at (40,22)", true, Array.Empty<string>(), closedRoom: true);

            Assert.Contains("Anna", open.Description);
            Assert.Contains("door", open.Description);
            Assert.DoesNotContain("door", closed.Description);
        }
    }
}
