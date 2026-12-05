using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record BuiltCount(string Label, int Count);

    public sealed record DayRecord(int Day)
    {
        private const int MostGoalCharacters = 50;

        public IReadOnlyList<string> Raids { get; init; } = Array.Empty<string>();
        public int HostilesKilled { get; init; }
        public int HostilesDowned { get; init; }
        public int HostilesFled { get; init; }
        public int HostilesStillHere { get; init; }
        public IReadOnlyList<string> Downed { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> BadlyHurt { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> Died { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> Joined { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> Left { get; init; } = Array.Empty<string>();
        public IReadOnlyList<BuiltCount> Built { get; init; } = Array.Empty<BuiltCount>();
        public IReadOnlyList<string> GoalsSet { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> GoalsClosed { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> EventsAnswered { get; init; } = Array.Empty<string>();

        public int HostilesSeen => HostilesKilled + HostilesDowned + HostilesFled + HostilesStillHere;

        public static IReadOnlyList<string> With(IReadOnlyList<string> entries, string entry)
        {
            return entries.Contains(entry) ? entries : entries.Append(entry).ToList();
        }

        public DayRecord WithGoalChange(GoalChange change)
        {
            Goal goal = change.Goal;
            if (change.Ending == null)
                return this with { GoalsSet = With(GoalsSet, "#" + goal.Number + " " + (goal.Term == GoalTerm.Long ? "long" : "short") + ": " + SafeText.Cap(goal.Text, MostGoalCharacters)) };
            string ending = change.Ending == GoalEnding.Done ? "done" : "dropped";
            return this with { GoalsClosed = With(GoalsClosed, "#" + goal.Number + " " + ending) };
        }
    }

    public sealed class DayLog
    {
        public const string Header = "What happened, day by day:";
        public const int FullDays = 7;
        public const int BadlyHurtBelowHealthPercent = 60;
        private const int DaysPerWeek = 7;
        private const int MostBuiltLabels = 4;

        private readonly List<DayRecord> days = new List<DayRecord>();

        public IReadOnlyList<DayRecord> Days => days;

        public void Add(DayRecord day)
        {
            days.Add(day);
        }

        public void Restore(IEnumerable<DayRecord> saved)
        {
            days.Clear();
            days.AddRange(saved.OrderBy(day => day.Day));
        }

        public static string Section(IReadOnlyList<DayRecord> days)
        {
            if (days.Count == 0)
                return "";
            var text = new StringBuilder(Header);
            int firstFull = Math.Max(0, days.Count - FullDays);
            foreach (IGrouping<int, DayRecord> week in days.Take(firstFull).GroupBy(day => (day.Day - 1) / DaysPerWeek))
                text.Append("\n  ").Append(WeekLine(week.ToList()));
            foreach (DayRecord day in days.Skip(firstFull))
                text.Append("\n  ").Append(Line(day));
            return text.ToString();
        }

        public static string Line(DayRecord day)
        {
            var parts = new List<string>();
            foreach (string raid in day.Raids)
                parts.Add("raid \"" + raid + "\"");
            if (day.HostilesSeen > 0)
                parts.Add("hostiles: " + HostileOutcome(day.HostilesKilled, day.HostilesDowned, day.HostilesFled, day.HostilesStillHere));
            AddNames(parts, "downed", day.Downed);
            AddNames(parts, "badly hurt", day.BadlyHurt);
            AddNames(parts, "died", day.Died);
            AddNames(parts, "joined", day.Joined);
            AddNames(parts, "left", day.Left);
            if (day.Built.Count > 0)
                parts.Add("built " + BuiltText(day.Built));
            AddNames(parts, "goals set", day.GoalsSet);
            AddNames(parts, "goals closed", day.GoalsClosed);
            AddNames(parts, "answered", day.EventsAnswered);
            return "Day " + day.Day + ": " + (parts.Count == 0 ? "quiet." : string.Join("; ", parts) + ".");
        }

        public static string WeekLine(IReadOnlyList<DayRecord> week)
        {
            var parts = new List<string>();
            int raids = week.Sum(day => day.Raids.Count);
            if (raids > 0)
                parts.Add(raids + (raids == 1 ? " raid" : " raids"));
            if (week.Sum(day => day.HostilesSeen) > 0)
                parts.Add("hostiles: " + HostileOutcome(week.Sum(day => day.HostilesKilled), week.Sum(day => day.HostilesDowned), week.Sum(day => day.HostilesFled), week.Last().HostilesStillHere));
            AddNames(parts, "downed", week.SelectMany(day => day.Downed).Distinct().ToList());
            AddNames(parts, "died", week.SelectMany(day => day.Died).ToList());
            AddNames(parts, "joined", week.SelectMany(day => day.Joined).ToList());
            AddNames(parts, "left", week.SelectMany(day => day.Left).ToList());
            int built = week.Sum(day => day.Built.Sum(each => each.Count));
            if (built > 0)
                parts.Add("built " + built + " things");
            AddNames(parts, "goals closed", week.SelectMany(day => day.GoalsClosed).ToList());
            int answered = week.Sum(day => day.EventsAnswered.Count);
            if (answered > 0)
                parts.Add(answered + (answered == 1 ? " event answered" : " events answered"));
            int first = week.Min(day => day.Day);
            int last = week.Max(day => day.Day);
            string days = first == last ? "Day " + first : "Days " + first + "-" + last;
            return days + ": " + (parts.Count == 0 ? "quiet." : string.Join("; ", parts) + ".");
        }

        private static string HostileOutcome(int killed, int downed, int fled, int stillHere)
        {
            var outcome = new List<string>();
            if (killed > 0)
                outcome.Add(killed + " killed");
            if (downed > 0)
                outcome.Add(downed + " downed");
            if (fled > 0)
                outcome.Add(fled + " fled");
            if (stillHere > 0)
                outcome.Add(stillHere + " still on the map");
            return string.Join(", ", outcome);
        }

        private static string BuiltText(IReadOnlyList<BuiltCount> built)
        {
            List<BuiltCount> most = built.OrderByDescending(each => each.Count).ThenBy(each => each.Label).ToList();
            string shown = string.Join(", ", most.Take(MostBuiltLabels).Select(each => each.Count + " " + each.Label));
            int more = most.Skip(MostBuiltLabels).Sum(each => each.Count);
            return more > 0 ? shown + " and " + more + " more" : shown;
        }

        private static void AddNames(List<string> parts, string what, IReadOnlyList<string> names)
        {
            if (names.Count > 0)
                parts.Add(what + " " + string.Join(", ", names));
        }
    }
}
