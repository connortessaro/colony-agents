using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class RoomTemperatures
    {
        private const string TemperatureCategory = "Temperature";

        public static TemperatureFacts Read(Map map, IReadOnlyList<Pawn> colonists)
        {
            Dictionary<Room, List<string>> climateByRoom = ClimateBuildingsByRoom(map);
            List<RoomTemperature> rooms = map.regionGrid.AllRooms
                .Where(room => room.ProperRoom && !room.Fogged && !room.IsDoorway && !room.PsychologicallyOutdoors)
                .Select(room => Reading(map, room, climateByRoom))
                .ToList();
            List<FloatRange> comfort = colonists.Select(pawn => pawn.ComfortableTemperatureRange()).ToList();
            return new TemperatureFacts(rooms, comfort.Max(range => range.min), comfort.Min(range => range.max));
        }

        private static RoomTemperature Reading(Map map, Room room, Dictionary<Room, List<string>> climateByRoom)
        {
            IntVec3 cell = room.Cells.Where(each => each.Standable(map)).Concat(room.Cells).First();
            string role = room.Role == RoomRoleDefOf.None || room.Role == null ? "" : room.Role.label;
            return new RoomTemperature(role, cell.x, cell.z, room.Temperature, room.CellCount, room.OpenRoofCount == 0)
            {
                Climate = climateByRoom.TryGetValue(room, out List<string>? labels) ? labels : new List<string>(),
                Quality = IsBedroomDiningOrRecRoom(room) ? Quality(room) : null,
            };
        }

        private static bool IsBedroomDiningOrRecRoom(Room room)
        {
            return room.Role == RoomRoleDefOf.Bedroom || room.Role == RoomRoleDefOf.Barracks
                || room.Role?.Worker is RoomRoleWorker_DiningRoom || room.Role?.Worker is RoomRoleWorker_RecRoom;
        }

        private static RoomQuality Quality(Room room)
        {
            return new RoomQuality(Stage(room, RoomStatDefOf.Impressiveness), Stage(room, RoomStatDefOf.Beauty), Stage(room, RoomStatDefOf.Cleanliness), Stage(room, RoomStatDefOf.Space))
            {
                Owners = room.ContainedBeds
                    .Where(bed => bed.def.building.bed_humanlike && !bed.ForPrisoners && !bed.Medical)
                    .SelectMany(bed => bed.OwnersForReading)
                    .Select(pawn => pawn.Name.ToStringShort)
                    .Distinct()
                    .ToList(),
            };
        }

        private static string Stage(Room room, RoomStatDef stat)
        {
            float score = room.GetStat(stat);
            return stat.GetScoreStage(score)?.label ?? stat.ScoreToString(score);
        }

        private static Dictionary<Room, List<string>> ClimateBuildingsByRoom(Map map)
        {
            var byRoom = new Dictionary<Room, List<string>>();
            foreach (Building building in map.listerBuildings.allBuildingsColonist.Where(IsHeaterOrCooler))
            {
                if (building is Building_Cooler)
                {
                    Add(byRoom, (building.Position + IntVec3.South.RotatedBy(building.Rotation)).GetRoom(map), Label(building, building.def.label));
                    Add(byRoom, (building.Position + IntVec3.North.RotatedBy(building.Rotation)).GetRoom(map), Label(building, building.def.label + " exhaust"));
                }
                else
                {
                    Add(byRoom, building.GetRoom(), Label(building, building.def.label));
                }
            }
            return byRoom;
        }

        private static bool IsHeaterOrCooler(Building building)
        {
            return building.def.designationCategory?.defName == TemperatureCategory
                && (building.TryGetComp<CompTempControl>() != null || building.TryGetComp<CompHeatPusher>() != null);
        }

        private static string Label(Building building, string label)
        {
            if (building.TryGetComp<CompPowerTrader>() is CompPowerTrader power && !power.PowerOn)
                return label + " without power";
            if (building.TryGetComp<CompRefuelable>() is CompRefuelable fuel && !fuel.HasFuel)
                return label + " without fuel";
            return label;
        }

        private static void Add(Dictionary<Room, List<string>> byRoom, Room? room, string label)
        {
            if (room == null)
                return;
            if (!byRoom.TryGetValue(room, out List<string>? labels))
                byRoom[room] = labels = new List<string>();
            labels.Add(label);
        }
    }
}
