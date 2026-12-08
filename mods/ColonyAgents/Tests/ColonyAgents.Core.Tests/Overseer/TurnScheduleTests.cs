using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class TurnScheduleTests
    {
        private const int AnsweredTick = 100_000;
        private const long AnsweredAt = 1_000_000;
        private const long TenSecondsLater = AnsweredAt + 10_000;
        private const long FailedAt = 2_000_000;

        private static TurnSchedule AnsweredSchedule(OverseerWakes wakes, bool hostilesOnMap = false)
        {
            var schedule = new TurnSchedule(wakes) { HostilesOnMap = hostilesOnMap };
            schedule.Sent();
            schedule.Answered(AnsweredTick, AnsweredAt);
            return schedule;
        }

        private static TurnSchedule AnsweredSchedule(bool hostilesOnMap = false) => AnsweredSchedule(new OverseerWakes(), hostilesOnMap);

        private static void OweChoice(OverseerWakes wakes) => wakes.Choices.See(new[] { 1234 });

        [Fact]
        public void ANewGameTakesItsFirstTurnAtOnce()
        {
            Assert.True(new TurnSchedule(new OverseerWakes()).IsDue(0, 1));
        }

        [Fact]
        public void InPeaceTheNextTurnComesAnEighthOfADayLater()
        {
            TurnSchedule schedule = AnsweredSchedule();

            Assert.False(schedule.IsDue(AnsweredTick + 7499, TenSecondsLater));
            Assert.True(schedule.IsDue(AnsweredTick + 7500, TenSecondsLater));
        }

        [Fact]
        public void WhileHostilesAreOnTheMapTheNextTurnComesAfterTenSecondsOfNormalSpeed()
        {
            TurnSchedule schedule = AnsweredSchedule(hostilesOnMap: true);

            Assert.False(schedule.IsDue(AnsweredTick + 599, TenSecondsLater));
            Assert.True(schedule.IsDue(AnsweredTick + 600, TenSecondsLater));
        }

        [Fact]
        public void HostilesArrivingInPeaceShortenTheWaitAlreadyRunning()
        {
            TurnSchedule schedule = AnsweredSchedule();
            int tick = AnsweredTick + 2000;
            Assert.False(schedule.IsDue(tick, TenSecondsLater));

            schedule.HostilesOnMap = true;

            Assert.True(schedule.IsDue(tick, TenSecondsLater));
        }

        [Fact]
        public void AWakeMakesATurnDueBeforeTheTimedTurn()
        {
            var wakes = new OverseerWakes();
            TurnSchedule schedule = AnsweredSchedule(wakes);

            OweChoice(wakes);

            Assert.True(schedule.IsDue(AnsweredTick + 1, TenSecondsLater));
        }

        [Fact]
        public void EveryTurnWaitsTenRealSecondsAfterAnAnswer()
        {
            var wakes = new OverseerWakes();
            TurnSchedule schedule = AnsweredSchedule(wakes, hostilesOnMap: true);
            OweChoice(wakes);

            Assert.False(schedule.IsDue(AnsweredTick + 600, TenSecondsLater - 1));
            Assert.True(schedule.IsDue(AnsweredTick + 600, TenSecondsLater));
        }

        [Fact]
        public void NoSecondTurnIsSentWhileOneWaitsForTheModel()
        {
            var wakes = new OverseerWakes();
            TurnSchedule schedule = AnsweredSchedule(wakes);
            schedule.Sent();

            OweChoice(wakes);

            Assert.False(schedule.IsDue(AnsweredTick + 7500, TenSecondsLater));
            Assert.False(schedule.IsDueWhilePaused(eventWindowHoldsTheGame: true, TenSecondsLater));
        }

        [Fact]
        public void AFailedRequestIsTriedAgainAfterThirtySecondsWithItsWakeStillOwed()
        {
            var wakes = new OverseerWakes();
            TurnSchedule schedule = AnsweredSchedule(wakes);
            OweChoice(wakes);
            string reason = wakes.Reason;
            schedule.Sent();

            Assert.Equal(30, schedule.Failed(FailedAt));

            Assert.False(schedule.IsDue(AnsweredTick + 1, FailedAt + 29_999));
            Assert.True(schedule.IsDue(AnsweredTick + 1, FailedAt + 30_000));
            Assert.Equal(reason, wakes.Reason);
        }

        [Fact]
        public void EachFailureInARowDoublesTheWaitUpToFiveMinutes()
        {
            TurnSchedule schedule = AnsweredSchedule();

            int[] waits = Enumerable.Range(0, 6).Select(_ =>
            {
                schedule.Sent();
                return schedule.Failed(FailedAt);
            }).ToArray();

            Assert.Equal(new[] { 30, 60, 120, 240, 300, 300 }, waits);
            Assert.Equal(6, schedule.FailuresInARow);
        }

        [Fact]
        public void AnAnswerStartsTheRetryWaitOverAtThirtySeconds()
        {
            TurnSchedule schedule = AnsweredSchedule();
            schedule.Sent();
            schedule.Failed(FailedAt);
            schedule.Sent();
            schedule.Failed(FailedAt);

            schedule.Sent();
            schedule.Answered(AnsweredTick, FailedAt);
            schedule.Sent();

            Assert.Equal(30, schedule.Failed(FailedAt));
        }

        [Fact]
        public void ADroppedReplyOwesItsWakeAgainWithNoRetryWait()
        {
            var wakes = new OverseerWakes();
            TurnSchedule schedule = AnsweredSchedule(wakes);
            OweChoice(wakes);
            schedule.Sent();

            schedule.Dropped();

            Assert.True(schedule.IsDue(AnsweredTick + 1, TenSecondsLater));
            Assert.Equal(0, schedule.FailuresInARow);
        }

        [Fact]
        public void PressingPlayOwesATurnAtOnceEvenDuringARetryWait()
        {
            var wakes = new OverseerWakes();
            TurnSchedule schedule = AnsweredSchedule(wakes);
            schedule.Sent();
            schedule.Failed(FailedAt);

            schedule.PlayPressed();

            Assert.True(schedule.IsDue(AnsweredTick + 1, FailedAt + 1));
            Assert.Equal(0, schedule.FailuresInARow);
        }

        [Fact]
        public void AnEventWindowThatHoldsTheGamePausedGivesTheOverseerATurn()
        {
            TurnSchedule schedule = AnsweredSchedule();

            Assert.True(schedule.IsDueWhilePaused(eventWindowHoldsTheGame: true, TenSecondsLater));
        }

        [Fact]
        public void APauseWithNoEventWindowGivesNoTurn()
        {
            TurnSchedule schedule = AnsweredSchedule();

            Assert.False(schedule.IsDueWhilePaused(eventWindowHoldsTheGame: false, TenSecondsLater));
        }

        [Fact]
        public void APausedTurnStillWaitsTenRealSecondsAfterAnAnswer()
        {
            TurnSchedule schedule = AnsweredSchedule();

            Assert.False(schedule.IsDueWhilePaused(eventWindowHoldsTheGame: true, TenSecondsLater - 1));
        }
    }
}
