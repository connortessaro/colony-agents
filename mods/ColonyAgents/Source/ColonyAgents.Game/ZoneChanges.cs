using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public static class ZoneChanges
    {
        public static ActionResult Delete(Map map, DeleteZone order)
        {
            Zone? zone = PickZone(map, order.Zone, out string refusal);
            if (zone == null)
                return new Refused(refusal);
            string label = zone.label;
            int cellCount = zone.CellCount;
            zone.Delete(false);
            return new Done(ZoneRules.Deleted(label, cellCount));
        }

        public static ActionResult Shrink(Map map, ShrinkZone order)
        {
            Zone? zone = PickZone(map, order.Zone, out string refusal);
            if (zone == null)
                return new Refused(refusal);
            List<ZoneCell> cells = zone.Cells.Select(cell => new ZoneCell(cell.x, cell.z)).ToList();
            ShrinkPlan plan = ZoneRules.Shrink(order with { Zone = zone.label }, cells);
            if (plan is ShrinkRefused refused)
                return new Refused(refused.Reason);
            var removal = (CellsToRemove)plan;
            foreach (ZoneCell cell in removal.Cells)
                zone.RemoveCell(new IntVec3(cell.X, 0, cell.Z));
            if (zone.CellCount > 0)
                zone.CheckContiguous();
            return new Done(removal.Done);
        }

        private static Zone? PickZone(Map map, string asked, out string refusal)
        {
            List<Zone> zones = map.zoneManager.AllZones.ToList();
            ZonePick pick = StorageRules.PickZone(asked, zones.Select(zone => zone.label).ToList(), "zone");
            refusal = pick is ZoneNotPicked notPicked ? notPicked.Reason : "";
            return pick is ZonePicked picked ? zones.First(zone => zone.label == picked.Label) : null;
        }
    }
}
