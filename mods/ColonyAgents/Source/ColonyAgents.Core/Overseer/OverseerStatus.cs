using System;

namespace ColonyAgents.Core
{
    public enum StatusKind
    {
        Off,
        Stopped,
        Thinking,
        Waiting,
        Retrying,
    }

    public sealed record StatusView(StatusKind Kind, int Number, string Reason);

    public static class OverseerStatus
    {
        public const int TicksPerHour = 2500;

        public static StatusView Read(OverseerControl control, bool turnInFlight, int failuresInARow, long millisecondsUntilNextTry, int ticksUntilTimedTurn)
        {
            if (!control.Plays)
                return control.StopReason.Length > 0
                    ? new StatusView(StatusKind.Stopped, 0, control.StopReason)
                    : new StatusView(StatusKind.Off, 0, "");
            if (turnInFlight)
                return new StatusView(StatusKind.Thinking, 0, "");
            if (failuresInARow > 0)
                return new StatusView(StatusKind.Retrying, RoundUp(millisecondsUntilNextTry, 1000), "");
            return new StatusView(StatusKind.Waiting, RoundUp(ticksUntilTimedTurn, TicksPerHour), "");
        }

        private static int RoundUp(long amount, int unit)
        {
            return (int)Math.Max(0, (amount + unit - 1) / unit);
        }
    }
}
