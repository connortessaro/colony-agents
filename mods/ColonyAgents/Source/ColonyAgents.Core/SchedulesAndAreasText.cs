using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record ColonistRoutine(string Name, IReadOnlyList<ScheduleKind> Hours, string? Area);

    public sealed record RoutineFacts(IReadOnlyList<ColonistRoutine> Colonists, IReadOnlyList<AreaReading> Areas);

    public static class SchedulesAndAreasText
    {
        public static string Section(RoutineFacts? facts)
        {
            if (facts == null)
                return "";
            var text = new StringBuilder();
            text.Append("Schedules and allowed areas:\n");
            List<ColonistRoutine> different = facts.Colonists.Where(colonist => !ScheduleRules.IsDefault(colonist.Hours)).ToList();
            text.Append("  Default schedule by hour: ").Append(ScheduleRules.Describe(ScheduleRules.Default)).Append('.');
            text.Append(different.Count == 0 ? " Every colonist keeps it.\n" : " Colonists with their own schedule:\n");
            foreach (ColonistRoutine colonist in different)
                text.Append("    ").Append(colonist.Name).Append(": ").Append(ScheduleRules.Describe(colonist.Hours)).Append('\n');
            text.Append("  Areas (").Append(AreaRules.AllowedAreasMade(facts.Areas)).Append(" of ").Append(AreaRules.MostAllowedAreas).Append(" allowed areas made): ")
                .Append(string.Join(", ", facts.Areas.Select(area => area.Label + " " + area.Cells + " cells"))).Append('\n');
            List<ColonistRoutine> restricted = facts.Colonists.Where(colonist => colonist.Area != null).ToList();
            if (restricted.Count == 0)
                text.Append("  No colonist is kept to an area.");
            else
                text.Append("  Kept to an area: ").Append(string.Join(", ", restricted.Select(colonist => colonist.Name + " in " + colonist.Area)))
                    .Append(". Everyone else may go anywhere.");
            return text.ToString();
        }
    }
}
