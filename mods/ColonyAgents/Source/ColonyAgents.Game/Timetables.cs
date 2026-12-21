using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Timetables
    {
        public static IReadOnlyList<ScheduleKind> Read(Pawn pawn)
        {
            if (pawn.timetable == null)
                return Array.Empty<ScheduleKind>();
            return Enumerable.Range(0, ScheduleRules.HoursPerDay).Select(hour => Kind(pawn.timetable.GetAssignment(hour))).ToList();
        }

        public static ActionResult Set(Pawn pawn, SetSchedule change)
        {
            if (pawn.timetable == null)
                return new Refused("you have no schedule");
            IReadOnlyList<ScheduleKind> before = Read(pawn);
            IReadOnlyList<ScheduleKind> after = ScheduleRules.Set(before, change.FromHour, change.ToHour, change.Kind);
            string? tooLittleSleep = ScheduleRules.TooLittleSleep(before, after);
            if (tooLittleSleep != null)
                return new Refused(tooLittleSleep);
            TimeAssignmentDef assignment = Assignment(change.Kind);
            foreach (int hour in ScheduleRules.Hours(change.FromHour, change.ToHour))
                pawn.timetable.SetAssignment(hour, assignment);
            return new Done(ScheduleRules.Done(change.FromHour, change.ToHour, change.Kind, Read(pawn)));
        }

        private static ScheduleKind Kind(TimeAssignmentDef assignment)
        {
            if (assignment == TimeAssignmentDefOf.Sleep) return ScheduleKind.Sleep;
            if (assignment == TimeAssignmentDefOf.Work) return ScheduleKind.Work;
            if (assignment == TimeAssignmentDefOf.Joy) return ScheduleKind.Joy;
            if (assignment == TimeAssignmentDefOf.Meditate) return ScheduleKind.Meditate;
            return ScheduleKind.Anything;
        }

        private static TimeAssignmentDef Assignment(ScheduleKind kind)
        {
            switch (kind)
            {
                case ScheduleKind.Sleep: return TimeAssignmentDefOf.Sleep;
                case ScheduleKind.Work: return TimeAssignmentDefOf.Work;
                case ScheduleKind.Joy: return TimeAssignmentDefOf.Joy;
                case ScheduleKind.Meditate: return TimeAssignmentDefOf.Meditate;
                case ScheduleKind.Anything: return TimeAssignmentDefOf.Anything;
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "no time assignment for this schedule kind");
            }
        }
    }
}
