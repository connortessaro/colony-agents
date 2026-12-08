namespace ColonyAgents.Core
{
    public static class GameTime
    {
        public const int TicksPerHour = 2500;
        public const int TicksPerDay = 24 * TicksPerHour;

        public static int DayNumber(int tick)
        {
            return tick / TicksPerDay + 1;
        }
    }
}
