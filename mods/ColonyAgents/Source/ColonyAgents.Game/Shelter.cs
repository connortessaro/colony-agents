using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public static class Shelter
    {
        public static IReadOnlyList<RoomReading> EnclosedRooms(Map map)
        {
            return map.regionGrid.AllRooms
                .Where(room => room.ProperRoom && !room.Fogged && !room.PsychologicallyOutdoors)
                .Select(Reading)
                .ToList();
        }

        private static RoomReading Reading(Room room)
        {
            CellRect extent = room.ExtentsClose;
            return new RoomReading(room.CellCount, room.CellCount - room.OpenRoofCount, extent.minX, extent.minZ, extent.maxX, extent.maxZ);
        }
    }
}
