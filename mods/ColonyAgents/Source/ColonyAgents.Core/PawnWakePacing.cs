using System;

namespace ColonyAgents.Core
{
    public static class PawnWakePacing
    {
        public const int BaseWaitSeconds = 10;
        public const int MostBackoffMultiplier = 3;
        public const int AfterFailureWaitSeconds = 30;

        public static int WaitSecondsAfterAnswer(int unchangedStreak)
        {
            int multiplier = Math.Min(Math.Max(unchangedStreak, 1), MostBackoffMultiplier);
            return BaseWaitSeconds * multiplier;
        }
    }
}
