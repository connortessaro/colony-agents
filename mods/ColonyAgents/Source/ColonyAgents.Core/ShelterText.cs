using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record RoomReading(int CellCount, int RoofedCells, int FromX, int FromZ, int ToX, int ToZ);

    public static class ShelterText
    {
        private const int MostRoomsShown = 3;

        public static string Line(IReadOnlyList<RoomReading> enclosedRooms)
        {
            List<RoomReading> roofed = Largest(enclosedRooms.Where(room => room.RoofedCells >= room.CellCount));
            List<RoomReading> unfinished = Largest(enclosedRooms.Where(room => room.RoofedCells < room.CellCount));
            string line = roofed.Count == 0
                ? "Shelter: no roofed room. Colonists sleep in the open and have nowhere to take shelter; build_room lays out a closed room, and the game roofs it once its walls stand."
                : "Shelter: roofed rooms: " + string.Join("; ", roofed.Select(Describe)) + ".";
            if (unfinished.Count > 0)
                line += " Closed rooms with an unfinished roof: "
                    + string.Join("; ", unfinished.Select(room => Describe(room) + ", " + room.RoofedCells + " of " + room.CellCount + " cells roofed")) + ".";
            return line;
        }

        private static List<RoomReading> Largest(IEnumerable<RoomReading> rooms)
        {
            return rooms.OrderByDescending(room => room.CellCount).Take(MostRoomsShown).ToList();
        }

        private static string Describe(RoomReading room)
        {
            return room.CellCount + " cells, (" + room.FromX + "," + room.FromZ + ") to (" + room.ToX + "," + room.ToZ + ")";
        }
    }
}
