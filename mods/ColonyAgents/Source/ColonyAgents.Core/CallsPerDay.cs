using System;

namespace ColonyAgents.Core
{
    public sealed class CallsPerDay
    {
        public const int TicksPerDay = 60_000;
        public const int DefaultMostCallsPerDay = 250;

        private int countedDay = -1;
        private int callsOnCountedDay;

        public static int MostForColony(int mostPerColonist, int colonistCount)
        {
            return mostPerColonist * Math.Max(1, colonistCount);
        }

        public static int DayNumber(int tick)
        {
            return tick / TicksPerDay + 1;
        }

        public bool LimitReached(int tick, int mostCallsPerDay)
        {
            int callsToday = DayNumber(tick) == countedDay ? callsOnCountedDay : 0;
            return callsToday >= mostCallsPerDay;
        }

        public void Count(int tick)
        {
            int day = DayNumber(tick);
            if (day != countedDay)
            {
                countedDay = day;
                callsOnCountedDay = 0;
            }
            callsOnCountedDay++;
        }
    }
}
