using System;

namespace ColonyAgents.Core
{
    public sealed class CallsPerDay
    {
        public const int TicksPerDay = 60_000;
        public const int DefaultMostCallsPerDay = 250;

        public CallsPerDay()
            : this(-1, 0)
        {
        }

        public CallsPerDay(int countedDay, int callsOnCountedDay)
        {
            CountedDay = countedDay;
            CallsOnCountedDay = callsOnCountedDay;
        }

        public int CountedDay { get; private set; }
        public int CallsOnCountedDay { get; private set; }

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
            int callsToday = DayNumber(tick) == CountedDay ? CallsOnCountedDay : 0;
            return callsToday >= mostCallsPerDay;
        }

        public void Count(int tick)
        {
            int day = DayNumber(tick);
            if (day != CountedDay)
            {
                CountedDay = day;
                CallsOnCountedDay = 0;
            }
            CallsOnCountedDay++;
        }
    }
}
