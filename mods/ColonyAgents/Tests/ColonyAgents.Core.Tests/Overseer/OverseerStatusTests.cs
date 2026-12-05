using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class OverseerStatusTests
    {
        private static readonly OverseerControl Playing = new OverseerControl(OverseerMode.Play, 1);

        [Fact]
        public void AnOverseerNobodyStartedIsOff()
        {
            StatusView status = OverseerStatus.Read(new OverseerControl(OverseerMode.Off, 0), turnInFlight: false, failuresInARow: 0, millisecondsUntilNextTry: 0, ticksUntilTimedTurn: 0);

            Assert.Equal(StatusKind.Off, status.Kind);
        }

        [Fact]
        public void AnOverseerThatStoppedItselfSaysWhy()
        {
            OverseerControl stopped = Playing.Stop("the service refused the key (HTTP 401)");

            StatusView status = OverseerStatus.Read(stopped, turnInFlight: false, failuresInARow: 0, millisecondsUntilNextTry: 0, ticksUntilTimedTurn: 0);

            Assert.Equal(StatusKind.Stopped, status.Kind);
            Assert.Equal("the service refused the key (HTTP 401)", status.Reason);
        }

        [Fact]
        public void AnOverseerWaitingForTheModelIsThinking()
        {
            StatusView status = OverseerStatus.Read(Playing, turnInFlight: true, failuresInARow: 2, millisecondsUntilNextTry: 0, ticksUntilTimedTurn: 0);

            Assert.Equal(StatusKind.Thinking, status.Kind);
        }

        [Fact]
        public void AfterAFailedRequestTheStatusCountsTheSecondsToTheRetry()
        {
            StatusView status = OverseerStatus.Read(Playing, turnInFlight: false, failuresInARow: 2, millisecondsUntilNextTry: 44_200, ticksUntilTimedTurn: 0);

            Assert.Equal(new StatusView(StatusKind.Retrying, 45, ""), status);
        }

        [Fact]
        public void BetweenTurnsTheStatusCountsTheHoursToTheNextTimedTurn()
        {
            StatusView status = OverseerStatus.Read(Playing, turnInFlight: false, failuresInARow: 0, millisecondsUntilNextTry: 0, ticksUntilTimedTurn: 5_100);

            Assert.Equal(new StatusView(StatusKind.Waiting, 3, ""), status);
        }

        [Fact]
        public void ATurnThatIsAlreadyDueCountsZeroHours()
        {
            StatusView status = OverseerStatus.Read(Playing, turnInFlight: false, failuresInARow: 0, millisecondsUntilNextTry: 0, ticksUntilTimedTurn: -300);

            Assert.Equal(0, status.Number);
        }
    }
}
