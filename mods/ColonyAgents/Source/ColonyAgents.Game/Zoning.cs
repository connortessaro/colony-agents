using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Zoning
    {
        public static ActionResult Place(Pawn pawn, PlaceZone order)
        {
            Map? map = pawn.MapHeld;
            if (map == null)
                return new Refused("you are not on a map");
            if (map != Find.CurrentMap)
                return new Refused("you are not on the map in view, and only that map can be zoned");
            string? tooBig = ZoneRules.TooBig(order);
            if (tooBig != null)
                return new Refused(tooBig);

            Designator_ZoneAdd designator = order.Kind == ZoneKind.Growing ? new Designator_ZoneAdd_Growing() : new Designator_ZoneAddStockpile_Resources();
            var usable = new List<MapCell>();
            int outsideMap = 0, notSeen = 0, inAZone = 0, blocked = 0, poorSoil = 0;
            for (int x = order.FromX; x <= order.ToX; x++)
            {
                for (int z = order.FromZ; z <= order.ToZ; z++)
                {
                    var cell = new IntVec3(x, 0, z);
                    if (!cell.InBounds(map))
                        outsideMap++;
                    else if (cell.Fogged(map))
                        notSeen++;
                    else if (map.zoneManager.ZoneAt(cell) != null)
                        inAZone++;
                    else if (designator.CanDesignateCell(cell).Accepted)
                        usable.Add(new MapCell(x, z));
                    else if (order.Kind == ZoneKind.Growing && Designator_ZoneAdd.IsZoneableCell(cell, map).Accepted)
                        poorSoil++;
                    else
                        blocked++;
                }
            }

            var facts = new ZoneFacts(order, new ZoneCells(usable.Count, outsideMap, notSeen, inAZone, blocked, poorSoil),
                NobodyCanGrow: map.mapPawns.FreeColonistsSpawned.All(colonist => colonist.WorkTypeIsDisabled(WorkTypeDefOf.Growing)));
            string? refusal = ZoneRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);

            Zone zone = order.Kind == ZoneKind.Growing
                ? new Zone_Growing(map.zoneManager)
                : new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
            map.zoneManager.RegisterZone(zone);
            foreach (MapCell cell in ZoneRules.LargestPiece(usable))
                zone.AddCell(new IntVec3(cell.X, 0, cell.Z));
            if (zone is Zone_Stockpile stockpile)
                stockpile.slotGroup.RemoveHaulDesignationOnStoredThings();
            string plant = zone is Zone_Growing growing ? growing.PlantDefToGrow.label : "";
            return new Done(ZoneRules.Made(facts, zone.label, zone.CellCount, plant));
        }
    }
}
