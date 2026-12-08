using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class MedicalBedToolTests
    {
        [Fact]
        public void AToolCallMarksTheBedAtACellAsMedicalOrNot()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("medical_bed", @"{""x"":10,""z"":12,""medical"":""yes""}"), ToolSets.Overseer, out ColonistAction? on, out _));
            Assert.Equal(new MarkMedicalBed(10, 12, true), on);
            Assert.True(ToolCallAction.TryMake(new ToolCall("medical_bed", @"{""x"":10,""z"":12,""medical"":""no""}"), ToolSets.Overseer, out ColonistAction? off, out _));
            Assert.Equal(new MarkMedicalBed(10, 12, false), off);
        }

        [Fact]
        public void AnAnswerOtherThanYesOrNoIsRefused()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("medical_bed", @"{""x"":10,""z"":12,""medical"":""maybe""}"), ToolSets.Overseer, out _, out string error));
            Assert.Contains("yes", error);
            Assert.Contains("no", error);
        }

        [Fact]
        public void TheOverseerIsToldHowToCareForTheSickAndWounded()
        {
            Assert.Contains("medical_bed", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("Doctor", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("medicine", OverseerText.SystemFor(ToolSets.Overseer));
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameOrder()
        {
            Assert.True(ActionText.TryParse("medical_bed 10 12 yes", out ColonistAction? action, out _));
            Assert.Equal(new MarkMedicalBed(10, 12, true), action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
        }
    }
}
