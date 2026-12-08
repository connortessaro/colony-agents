using System;

namespace ColonyAgents.Core
{
    public sealed class TurnSchedule
    {
        private const int TicksBetweenTurns = 7500;
        private const int TicksBetweenTurnsInAFight = 600;
        private const long LeastRealMillisecondsBetweenTurns = 10000;

        private readonly OverseerWakes wakes;
        private bool turnInFlight;
        private int lastTurnTick = -TicksBetweenTurns;
        private long nextTurnRealMilliseconds;

        public TurnSchedule(OverseerWakes wakes)
        {
            this.wakes = wakes;
        }

        public bool HostilesOnMap { get; set; }

        public int FailuresInARow { get; private set; }

        private int NextTimedTurnTick => lastTurnTick + (HostilesOnMap ? TicksBetweenTurnsInAFight : TicksBetweenTurns);

        public bool IsDue(int tick, long nowMilliseconds)
        {
            if (turnInFlight || nowMilliseconds < nextTurnRealMilliseconds)
                return false;
            return TurnOwed(tick);
        }

        private bool TurnOwed(int tick)
        {
            return wakes.AnyOwed || tick >= NextTimedTurnTick;
        }

        public bool IsDueWhilePaused(bool eventWindowHoldsTheGame, long nowMilliseconds)
        {
            return eventWindowHoldsTheGame && !turnInFlight && nowMilliseconds >= nextTurnRealMilliseconds;
        }

        public void PlayPressed()
        {
            FailuresInARow = 0;
            nextTurnRealMilliseconds = 0;
            wakes.PlayPressed.Owe();
        }

        public void Sent()
        {
            turnInFlight = true;
            wakes.Taken();
        }

        public void Answered(int tick, long nowMilliseconds)
        {
            turnInFlight = false;
            FailuresInARow = 0;
            lastTurnTick = tick;
            nextTurnRealMilliseconds = nowMilliseconds + LeastRealMillisecondsBetweenTurns;
        }

        public int Failed(long nowMilliseconds)
        {
            turnInFlight = false;
            wakes.Failed();
            FailuresInARow++;
            int waitSeconds = RequestRules.RetryWaitSeconds(FailuresInARow);
            nextTurnRealMilliseconds = nowMilliseconds + waitSeconds * 1000L;
            return waitSeconds;
        }

        public void Dropped()
        {
            turnInFlight = false;
            wakes.Failed();
        }

        public StatusView Status(OverseerControl control, int tick, long nowMilliseconds)
        {
            if (!control.Plays)
                return control.StopReason.Length > 0
                    ? new StatusView(StatusKind.Stopped, 0, control.StopReason)
                    : new StatusView(StatusKind.Off, 0, "");
            if (turnInFlight)
                return new StatusView(StatusKind.Thinking, 0, "");
            if (FailuresInARow > 0)
                return new StatusView(StatusKind.Retrying, RoundUp(nextTurnRealMilliseconds - nowMilliseconds, 1000), "");
            if (TurnOwed(tick))
                return new StatusView(StatusKind.Due, 0, "");
            return new StatusView(StatusKind.Waiting, RoundUp(NextTimedTurnTick - tick, GameTime.TicksPerHour), "");
        }

        private static int RoundUp(long amount, int unit)
        {
            return (int)Math.Max(0, (amount + unit - 1) / unit);
        }
    }
}
