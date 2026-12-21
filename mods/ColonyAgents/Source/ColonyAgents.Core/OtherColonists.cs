using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum TendingNeed { None, InBed, OutOfBed }

    public sealed record OtherColonist(string Name, int CellX, int CellZ, string Job)
    {
        public int? MoodPercent { get; init; }
        public int? FoodPercent { get; init; }
        public int HealthPercent { get; init; } = 100;
        public bool Bleeding { get; init; }
        public TendingNeed Tending { get; init; }
        public bool Drafted { get; init; }
        public bool Downed { get; init; }
        public int? ComfortableDownToCelsius { get; init; }
        public IReadOnlyList<WorkPriorityReading> WorkPriorities { get; init; } = Array.Empty<WorkPriorityReading>();
        public string PlanNote { get; init; } = "";
    }

    public static class OtherColonists
    {
        public const int MostListed = 10;
        public const int MostJobCharacters = 60;
        public const int MostPlanNoteCharacters = 120;
        public const int TopWorkTypesShown = 3;

        public static IEnumerable<string> Lines(IReadOnlyList<OtherColonist> others, int fromX, int fromZ)
        {
            return ColonyText.Capped(others
                .Select(other => (other, distance: ColonyText.CellsAway(fromX, fromZ, other.CellX, other.CellZ)))
                .OrderBy(entry => entry.distance)
                .ThenBy(entry => entry.other.Name, StringComparer.Ordinal)
                .Select(entry => Line(entry.other, entry.distance)), MostListed);
        }

        private static string Line(OtherColonist other, int distance)
        {
            var parts = new List<string>
            {
                ColonyText.Shorten(other.Name) + " at (" + other.CellX + "," + other.CellZ + "), " + ColonyText.AwayText(distance),
                "now: " + FirstCharacters(other.Job.TrimEnd('.'), MostJobCharacters),
                HealthAndNeeds(other),
            };
            if (other.ComfortableDownToCelsius is int coldest)
                parts.Add("comfortable down to " + coldest + "C");
            if (other.Drafted)
                parts.Add("drafted");
            if (other.Downed)
                parts.Add("downed");
            List<string> topWork = TopWorkPriorities(other.WorkPriorities);
            if (topWork.Count > 0)
                parts.Add("works first at: " + string.Join(", ", topWork));
            if (other.PlanNote.Length > 0)
                parts.Add("plan: " + FirstCharacters(other.PlanNote, MostPlanNoteCharacters));
            return string.Join("; ", parts);
        }

        private static string HealthAndNeeds(OtherColonist other)
        {
            var parts = new List<string>();
            if (other.MoodPercent is int mood)
                parts.Add("mood " + mood + "%");
            if (other.FoodPercent is int food)
                parts.Add("food " + food + "%");
            parts.Add("health " + other.HealthPercent + "%");
            if (other.Bleeding)
                parts.Add("bleeding");
            if (TendingText(other.Tending) is string tending)
                parts.Add(tending);
            return string.Join(", ", parts);
        }

        private static string? TendingText(TendingNeed tending)
        {
            switch (tending)
            {
                case TendingNeed.None: return null;
                case TendingNeed.InBed: return "needs tending in bed";
                case TendingNeed.OutOfBed: return "needs tending out of bed";
                default: throw new ArgumentOutOfRangeException(nameof(tending), tending, "unknown tending need");
            }
        }

        private static List<string> TopWorkPriorities(IReadOnlyList<WorkPriorityReading> workPriorities)
        {
            return workPriorities
                .Where(work => !work.CannotDo && work.Priority > 0)
                .OrderBy(work => work.Priority)
                .Take(TopWorkTypesShown)
                .Select(work => ColonyText.Shorten(work.WorkType) + " " + work.Priority)
                .ToList();
        }

        private static string FirstCharacters(string text, int most)
        {
            string oneLine = text.Replace('\r', ' ').Replace('\n', ' ');
            if (oneLine.Length <= most)
                return oneLine;
            int keep = char.IsHighSurrogate(oneLine[most - 1]) ? most - 1 : most;
            return oneLine.Substring(0, keep) + "...";
        }
    }
}
