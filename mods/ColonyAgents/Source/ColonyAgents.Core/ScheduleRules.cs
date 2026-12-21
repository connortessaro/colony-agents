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
        public const int FewestSleepHours = 6;
        public const string KindsToSet = "sleep, work, recreation or anything";

        public static readonly IReadOnlyList<ScheduleKind> Default = Enumerable.Range(0, HoursPerDay)
            .Select(hour => hour > 5 && hour <= 21 ? ScheduleKind.Anything : ScheduleKind.Sleep)
            .ToList();

        public static bool IsHour(int hour)
        {
            return hour >= 0 && hour <= LastHour;
        }

        public static bool TryReadKindToSet(string word, out ScheduleKind kind)
        {
            switch (word.Trim().ToLowerInvariant())
            {
                case "sleep":
                    kind = ScheduleKind.Sleep;
                    return true;
                case "work":
                    kind = ScheduleKind.Work;
                    return true;
                case "recreation":
                case "joy":
                    kind = ScheduleKind.Joy;
                    return true;
                case "anything":
                    kind = ScheduleKind.Anything;
                    return true;
                default:
                    kind = ScheduleKind.Anything;
                    return false;
            }
        }

        public static IReadOnlyList<int> Hours(int fromHour, int toHour)
        {
            int count = (toHour - fromHour + HoursPerDay) % HoursPerDay + 1;
            return Enumerable.Range(0, count).Select(step => (fromHour + step) % HoursPerDay).ToList();
        }

        public static IReadOnlyList<ScheduleKind> Set(IReadOnlyList<ScheduleKind> day, int fromHour, int toHour, ScheduleKind kind)
        {
            var changed = day.ToList();
            foreach (int hour in Hours(fromHour, toHour))
                changed[hour] = kind;
            return changed;
        }

        public static string? TooLittleSleep(IReadOnlyList<ScheduleKind> before, IReadOnlyList<ScheduleKind> after)
        {
            int sleepBefore = before.Count(kind => kind == ScheduleKind.Sleep);
            int sleepLeft = after.Count(kind => kind == ScheduleKind.Sleep);
            if (sleepLeft >= FewestSleepHours || sleepLeft >= sleepBefore)
                return null;
            return "this leaves you " + sleepLeft + " sleep hours a day, and you need at least " + FewestSleepHours + ". Keep the night as sleep";
        }

        public static string Done(int fromHour, int toHour, ScheduleKind kind, IReadOnlyList<ScheduleKind> after)
        {
            string hours = fromHour == toHour ? "hour " + fromHour + " is" : "hours " + fromHour + "-" + toHour + " are";
            return hours + " now " + Word(kind) + "; your schedule: " + Describe(after);
        }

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
