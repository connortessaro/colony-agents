using System;

namespace ColonyAgents.Core
{
    public sealed class CallsPerDay
    {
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

        public bool LimitReached(int tick, int mostCallsPerDay)
        {
            int callsToday = GameTime.DayNumber(tick) == CountedDay ? CallsOnCountedDay : 0;
            return callsToday >= mostCallsPerDay;
        }

        public void Count(int tick)
        {
            int day = GameTime.DayNumber(tick);
            if (day != CountedDay)
            {
                CountedDay = day;
                CallsOnCountedDay = 0;
            }
            CallsOnCountedDay++;
        }
    }
}
