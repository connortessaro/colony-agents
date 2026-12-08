using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class OverseerControlTests
    {
        [Fact]
        public void HandingToTheSameModeIsNotAHandover()
        {
            var playing = new OverseerControl(OverseerMode.Play, 3);

            Assert.Equal(playing, playing.Hand(OverseerMode.Play));
        }

        [Fact]
        public void EveryChangeOfModeCountsOneHandover()
        {
            OverseerControl control = new OverseerControl(OverseerMode.Play, 0)
                .Hand(OverseerMode.Off)
                .Hand(OverseerMode.Play);

            Assert.Equal(new OverseerControl(OverseerMode.Play, 2), control);
        }

        [Fact]
        public void AReplyAskedUnderTheSameHandoverIsKept()
        {
            var control = new OverseerControl(OverseerMode.Play, 4);

            Assert.Null(control.WhyDrop(handoversWhenAsked: 4));
        }

        [Fact]
        public void AReplyAskedBeforeOffAndOnAgainIsDropped()
        {
            var asked = new OverseerControl(OverseerMode.Play, 4);
            OverseerControl now = asked.Hand(OverseerMode.Off).Hand(OverseerMode.Play);

            Assert.NotNull(now.WhyDrop(asked.Handovers));
        }

        [Fact]
        public void StoppingTurnsTheOverseerOffWithTheReason()
        {
            OverseerControl stopped = new OverseerControl(OverseerMode.Play, 2).Stop("the model file is missing");

            Assert.Equal(new OverseerControl(OverseerMode.Off, 3, "the model file is missing"), stopped);
        }

        [Fact]
        public void StoppingWhileOffIsNotAHandover()
        {
            OverseerControl stopped = new OverseerControl(OverseerMode.Off, 1).Stop("the service refused the key");

            Assert.Equal(1, stopped.Handovers);
        }

        [Fact]
        public void PressingPlayAfterAStopForgetsTheReason()
        {
            OverseerControl playing = new OverseerControl(OverseerMode.Play, 0).Stop("the service refused the key").Hand(OverseerMode.Play);

            Assert.Equal(new OverseerControl(OverseerMode.Play, 2), playing);
        }

        [Fact]
        public void TheModelLearnsThatADroppedReplyGaveNoOrders()
        {
            DecisionNote note = OverseerControl.DroppedReplyNote("control changed hands while the model was thinking");

            Refused refused = Assert.IsType<Refused>(note.Result);
            Assert.Contains("control changed hands", refused.Reason);
        }
    }
}
