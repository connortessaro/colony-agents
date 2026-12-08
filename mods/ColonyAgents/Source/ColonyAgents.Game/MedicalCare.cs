using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class MedicalCare
    {
        public static IReadOnlyList<MaterialAmount> MedicineOnMap(Map map)
        {
            return map.listerThings.ThingsInGroup(ThingRequestGroup.Medicine)
                .Where(thing => !thing.Position.Fogged(map))
                .GroupBy(thing => thing.def)
                .Select(kind => new MaterialAmount(kind.Key.label, kind.Sum(thing => thing.stackCount)))
                .ToList();
        }

        public static IReadOnlyList<BedReading> Beds(Map map)
        {
            return map.listerBuildings.AllBuildingsColonistOfClass<Building_Bed>()
                .Where(bed => bed.def.building.bed_humanlike && !bed.ForPrisoners)
                .Select(bed => new BedReading(bed.Position.x, bed.Position.z, bed.Medical))
                .ToList();
        }

        public static ActionResult MarkMedicalBed(Map map, MarkMedicalBed order)
        {
            var cell = new IntVec3(order.CellX, 0, order.CellZ);
            string where = "(" + order.CellX + "," + order.CellZ + ")";
            if (!cell.InBounds(map))
                return new Refused(where + " is outside the map");
            Building_Bed? bed = cell.GetThingList(map).OfType<Building_Bed>().FirstOrDefault(each => each.Faction == Faction.OfPlayer);
            if (bed == null)
                return new Refused("there is no colony bed at " + where + ". " + MedicalText.BedsLine(Beds(map)));
            string theBed = "the " + bed.LabelNoCount + " at " + where;
            if (order.Medical && !bed.def.building.bed_canBeMedical)
                return new Refused(theBed + " cannot be a medical bed");
            string kind = order.Medical ? "a medical bed" : "an ordinary bed";
            if (bed.Medical == order.Medical)
                return new Done(theBed + " is already " + kind);
            List<string> formerOwners = bed.OwnersForReading.Select(owner => owner.Name.ToStringShort).ToList();
            bed.Medical = order.Medical;
            string lost = formerOwners.Count == 0 ? "" : "; " + string.Join(", ", formerOwners) + (formerOwners.Count == 1 ? " no longer owns it" : " no longer own it");
            return new Done(theBed + " is now " + kind + lost);
        }
    }
}
