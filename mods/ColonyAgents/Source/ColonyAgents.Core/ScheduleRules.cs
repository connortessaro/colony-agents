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
        public const string KindsToSet = "sleep, work, joy or anything";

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
                case "joy":
                case "recreation":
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

        public static string Word(ScheduleKind kind)
        {
            return kind.ToString().ToLowerInvariant();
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

        public static bool IsDefault(IReadOnlyList<ScheduleKind> day)
        {
            return day.SequenceEqual(Default);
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

        public static string? TooLittleSleep(SetSchedule order, IReadOnlyList<ColonistRoutine> colonists)
        {
            if (order.Kind == ScheduleKind.Sleep)
                return null;
            var shortOfSleep = new List<string>();
            foreach (ColonistRoutine colonist in colonists)
            {
                int sleepLeft = Set(colonist.Hours, order.FromHour, order.ToHour, order.Kind).Count(kind => kind == ScheduleKind.Sleep);
                if (sleepLeft < FewestSleepHours)
                    shortOfSleep.Add(colonist.Name + " with " + sleepLeft);
            }
            if (shortOfSleep.Count == 0)
                return null;
            return "this leaves " + string.Join(", ", shortOfSleep) + " sleep hours a day, and a colonist needs at least " + FewestSleepHours
                + ". Keep the night as sleep, or set sleep hours first, such as schedule <colonist> 22 5 sleep";
        }

        public static string Done(IReadOnlyList<string> colonists, int fromHour, int toHour, ScheduleKind kind)
        {
            string hours = fromHour == toHour ? "hour " + fromHour + " is" : "hours " + fromHour + "-" + toHour + " are";
            return hours + " now " + Word(kind) + " for " + string.Join(", ", colonists);
        }
    }
}
