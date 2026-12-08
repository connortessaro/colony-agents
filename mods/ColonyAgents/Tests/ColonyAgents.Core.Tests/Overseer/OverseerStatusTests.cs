using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class OverseerStatusTests
    {
        private const int AnsweredTick = 100_000;
        private const long AnsweredAt = 1_000_000;
        private const long FailedAt = 2_000_000;
        private static readonly OverseerControl Playing = new OverseerControl(OverseerMode.Play, 1);

        private static TurnSchedule AnsweredSchedule()
        {
            var schedule = new TurnSchedule(new OverseerWakes());
            schedule.Sent();
            schedule.Answered(AnsweredTick, AnsweredAt);
            return schedule;
        }

        [Fact]
        public void AnOverseerNobodyStartedIsOff()
        {
            StatusView status = new TurnSchedule(new OverseerWakes()).Status(new OverseerControl(OverseerMode.Off, 0), 0, 0);

            Assert.Equal(StatusKind.Off, status.Kind);
        }

        [Fact]
        public void AnOverseerThatStoppedItselfSaysWhy()
        {
            OverseerControl stopped = Playing.Stop("the service refused the key (HTTP 401)");

            StatusView status = AnsweredSchedule().Status(stopped, AnsweredTick, AnsweredAt);

            Assert.Equal(StatusKind.Stopped, status.Kind);
            Assert.Equal("the service refused the key (HTTP 401)", status.Reason);
        }

        [Fact]
        public void AnOverseerWaitingForTheModelIsThinkingEvenAfterFailures()
        {
            TurnSchedule schedule = AnsweredSchedule();
            schedule.Sent();
            schedule.Failed(FailedAt);
            schedule.Sent();

            StatusView status = schedule.Status(Playing, AnsweredTick, FailedAt);

            Assert.Equal(StatusKind.Thinking, status.Kind);
        }

        [Fact]
        public void AfterAFailedRequestTheStatusCountsTheSecondsToTheRetry()
        {
            TurnSchedule schedule = AnsweredSchedule();
            schedule.Sent();
            schedule.Failed(FailedAt);

            StatusView status = schedule.Status(Playing, AnsweredTick, FailedAt + 15_800);

            Assert.Equal(new StatusView(StatusKind.Retrying, 15, ""), status);
        }

        [Fact]
        public void BetweenTurnsTheStatusCountsTheHoursToTheNextTimedTurn()
        {
            StatusView status = AnsweredSchedule().Status(Playing, AnsweredTick + 2_400, AnsweredAt);

            Assert.Equal(new StatusView(StatusKind.Waiting, 3, ""), status);
        }

        [Fact]
        public void ATimedTurnThatIsAlreadyDueIsDueInsteadOfZeroHoursAway()
        {
            StatusView status = AnsweredSchedule().Status(Playing, AnsweredTick + 7_800, AnsweredAt);

            Assert.Equal(StatusKind.Due, status.Kind);
        }

        [Fact]
        public void PressingPlayMakesATurnDueBeforeTheTimedTurnComes()
        {
            TurnSchedule schedule = AnsweredSchedule();
            schedule.PlayPressed();

            StatusView status = schedule.Status(Playing, AnsweredTick + 100, AnsweredAt + 60_000);

            Assert.Equal(StatusKind.Due, status.Kind);
        }
    }
}
