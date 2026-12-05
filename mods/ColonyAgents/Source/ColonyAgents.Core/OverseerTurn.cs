namespace ColonyAgents.Core
{
    public static class OverseerTurn
    {
        public const int TicksBetweenTurns = 7500;
        public const int TicksBetweenTurnsInAFight = 600;

        public static int NextTimedTurnTick(int lastTurnTick, bool hostilesOnMap)
        {
            return lastTurnTick + (hostilesOnMap ? TicksBetweenTurnsInAFight : TicksBetweenTurns);
        }

        public static bool IsDue(bool earlyTurnOwed, bool turnInFlight, int tick, int nextTurnTick, long nowMilliseconds, long nextTurnRealMilliseconds)
        {
            if (turnInFlight || nowMilliseconds < nextTurnRealMilliseconds)
                return false;
            return earlyTurnOwed || tick >= nextTurnTick;
        }

        public static bool IsDueWhilePaused(bool eventWindowHoldsTheGame, bool turnInFlight, long nowMilliseconds, long nextTurnRealMilliseconds)
        {
            return eventWindowHoldsTheGame && !turnInFlight && nowMilliseconds >= nextTurnRealMilliseconds;
        }
    }
}
