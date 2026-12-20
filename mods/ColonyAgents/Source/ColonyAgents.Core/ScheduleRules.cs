using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum ScheduleKind
    {
        Anything,
        Work,
        Joy,
        Sleep,
        Meditate,
    }

    public static class ScheduleRules
    {
        public const int HoursPerDay = 24;
        public const int LastHour = HoursPerDay - 1;

        public static readonly IReadOnlyList<ScheduleKind> Default = Enumerable.Range(0, HoursPerDay)
            .Select(hour => hour > 5 && hour <= 21 ? ScheduleKind.Anything : ScheduleKind.Sleep)
            .ToList();

        public static string Word(ScheduleKind kind)
        {
            return kind == ScheduleKind.Joy ? "recreation" : kind.ToString().ToLowerInvariant();
        }

        public static string Describe(IReadOnlyList<ScheduleKind> day)
        {
            int start = Enumerable.Range(0, HoursPerDay).FirstOrDefault(hour => day[hour] != day[(hour + LastHour) % HoursPerDay], -1);
            if (start < 0)
                return Word(day[0]) + " all day";
            var runs = new List<string>();
            int runStart = start;
            for (int step = 1; step <= HoursPerDay; step++)
            {
                int hour = (start + step) % HoursPerDay;
                int previous = (hour + LastHour) % HoursPerDay;
                if (step < HoursPerDay && day[hour] == day[previous])
                    continue;
                runs.Add(Word(day[runStart]) + " " + (runStart == previous ? runStart.ToString() : runStart + "-" + previous));
                runStart = hour;
            }
            return string.Join(", ", runs);
        }
    }
}
