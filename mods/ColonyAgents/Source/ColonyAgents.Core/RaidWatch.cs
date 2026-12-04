namespace ColonyAgents.Core
{
    public enum RaidChange { None, Began, Ended }

    public sealed class RaidWatch
    {
        public bool Underway { get; private set; }
        public bool TurnOwed { get; private set; }

        public RaidChange See(int activeHostiles)
        {
            if (activeHostiles > 0 && !Underway)
            {
                Underway = true;
                TurnOwed = true;
                return RaidChange.Began;
            }
            if (activeHostiles == 0 && Underway)
            {
                Underway = false;
                TurnOwed = false;
                return RaidChange.Ended;
            }
            return RaidChange.None;
        }

        public void TurnTaken()
        {
            TurnOwed = false;
        }
    }

    public static class OverseerTurn
    {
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
