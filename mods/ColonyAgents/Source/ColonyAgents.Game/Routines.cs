using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Routines
    {
        public static RoutineFacts Read(Map map, IReadOnlyList<Pawn> colonists)
        {
            return new RoutineFacts(colonists.Select(Routine).ToList(), Areas(map));
        }

        public static ActionResult SetSchedule(List<Pawn> colonists, SetSchedule order)
        {
            ColonistsPick pick = ColonistsPicking.Pick(order.Colonist, Names(colonists));
            if (pick is ColonistsRefused refused)
                return new Refused(refused.Reason);
            IReadOnlyList<string> names = ((ColonistsFound)pick).Names;
            string? tooLittleSleep = ScheduleRules.TooLittleSleep(order, Named(colonists, names).Select(Routine).ToList());
            if (tooLittleSleep != null)
                return new Refused(tooLittleSleep);
            TimeAssignmentDef assignment = Assignment(order.Kind);
            foreach (Pawn pawn in Named(colonists, names))
                foreach (int hour in ScheduleRules.Hours(order.FromHour, order.ToHour))
                    pawn.timetable?.SetAssignment(hour, assignment);
            return new Done(ScheduleRules.Done(names, order.FromHour, order.ToHour, order.Kind));
        }

        public static ActionResult AddToArea(Map map, AddToAllowedArea order)
        {
            AreaPick pick = AreaRules.PickForCells(order.Area, Areas(map));
            if (pick is AreaRefused refused)
                return new Refused(refused.Reason);
            CellRect rectangle = CellRect.FromLimits(order.FromX, order.FromZ, order.ToX, order.ToZ).ClipInsideMap(map);
            if (rectangle.IsEmpty)
                return new Refused("the rectangle lies outside the map, which runs from (0,0) to (" + (map.Size.x - 1) + "," + (map.Size.z - 1) + ")");
            Area area;
            if (pick is NewArea newArea)
            {
                if (!map.areaManager.TryMakeNewAllowed(out Area_Allowed made))
                    return new Refused("the game allows only " + AreaRules.MostAllowedAreas + " allowed areas and all are made");
                made.RenamableLabel = newArea.Label;
                area = made;
            }
            else
            {
                area = AreaLabeled(map, ((ExistingArea)pick).Label);
            }
            int added = 0;
            foreach (IntVec3 cell in rectangle.Cells.Where(cell => !area[cell]))
            {
                area[cell] = true;
                added++;
            }
            return new Done(AreaRules.CellsAdded(area.Label, added, area.TrueCount, pick is NewArea));
        }

        public static ActionResult Restrict(Map map, List<Pawn> colonists, RestrictColonist order)
        {
            ColonistsPick colonistsPick = ColonistsPicking.Pick(order.Colonist, Names(colonists));
            if (colonistsPick is ColonistsRefused colonistsRefused)
                return new Refused(colonistsRefused.Reason);
            List<AreaReading> areas = Areas(map);
            AreaPick areaPick = AreaRules.PickForRestriction(order.Area, areas);
            if (areaPick is AreaRefused areaRefused)
                return new Refused(areaRefused.Reason);
            IReadOnlyList<string> names = ((ColonistsFound)colonistsPick).Names;
            Area? area = areaPick is ExistingArea existing ? AreaLabeled(map, existing.Label) : null;
            foreach (Pawn pawn in Named(colonists, names))
                if (pawn.playerSettings != null)
                    pawn.playerSettings.AreaRestrictionInPawnCurrentMap = area;
            if (area == null)
                return new Done(AreaRules.Lifted(names));
            return new Done(AreaRules.Restricted(names, areas.First(reading => reading.Label == area.Label)));
        }

        private static ColonistRoutine Routine(Pawn pawn)
        {
            return new ColonistRoutine(pawn.Name.ToStringShort, Hours(pawn), pawn.playerSettings?.AreaRestrictionInPawnCurrentMap?.Label);
        }

        private static IReadOnlyList<ScheduleKind> Hours(Pawn pawn)
        {
            if (pawn.timetable == null)
                return ScheduleRules.Default;
            return Enumerable.Range(0, ScheduleRules.HoursPerDay).Select(hour => Kind(pawn.timetable.GetAssignment(hour))).ToList();
        }

        private static ScheduleKind Kind(TimeAssignmentDef assignment)
        {
            if (assignment == TimeAssignmentDefOf.Sleep)
                return ScheduleKind.Sleep;
            if (assignment == TimeAssignmentDefOf.Work)
                return ScheduleKind.Work;
            if (assignment == TimeAssignmentDefOf.Joy)
                return ScheduleKind.Joy;
            if (assignment != null && assignment == TimeAssignmentDefOf.Meditate)
                return ScheduleKind.Meditate;
            return ScheduleKind.Anything;
        }

        private static TimeAssignmentDef Assignment(ScheduleKind kind)
        {
            return kind switch
            {
                ScheduleKind.Sleep => TimeAssignmentDefOf.Sleep,
                ScheduleKind.Work => TimeAssignmentDefOf.Work,
                ScheduleKind.Joy => TimeAssignmentDefOf.Joy,
                _ => TimeAssignmentDefOf.Anything,
            };
        }

        internal static List<AreaReading> Areas(Map map)
        {
            return map.areaManager.AllAreas
                .Where(area => area.AssignableAsAllowed())
                .Select(area => new AreaReading(area.Label, area.TrueCount, area is Area_Home))
                .ToList();
        }

        internal static Area AreaLabeled(Map map, string label)
        {
            return map.areaManager.AllAreas.First(area => area.AssignableAsAllowed() && area.Label == label);
        }

        private static List<string> Names(List<Pawn> colonists)
        {
            return colonists.Select(pawn => pawn.Name.ToStringShort).ToList();
        }

        private static IEnumerable<Pawn> Named(List<Pawn> colonists, IReadOnlyList<string> names)
        {
            return colonists.Where(pawn => names.Contains(pawn.Name.ToStringShort));
        }
    }
}
