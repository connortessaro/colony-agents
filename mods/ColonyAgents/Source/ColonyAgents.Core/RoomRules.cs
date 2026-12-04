using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum RoomPiece { Wall, Door }

    public sealed record RoomCell(RoomPiece What, int X, int Z);

    public sealed record CheckedRoomCell(RoomCell Cell, bool AlreadyStands, string? Refusal);

    public sealed record RoomFacts(
        PlaceRoom Room,
        IReadOnlyList<CheckedRoomCell> Cells,
        bool NobodyCanConstruct,
        bool NobodyHasConstructionOn,
        int SkillNeeded,
        int BestSkillLevel,
        IReadOnlyList<MaterialCount> Materials);

    public static class RoomRules
    {
        public const int SmallestInnerSide = 3;
        public const int LargestInnerSide = 9;
        private const int MostBlockedCellsNamed = 3;

        public static string? SizeRefusal(PlaceRoom room)
        {
            if (!IsAllowedSide(room.InnerWidth))
                return "a room's inner width must be " + SmallestInnerSide + " to " + LargestInnerSide + " cells, not " + room.InnerWidth;
            if (!IsAllowedSide(room.InnerDepth))
                return "a room's inner depth must be " + SmallestInnerSide + " to " + LargestInnerSide + " cells, not " + room.InnerDepth;
            return null;
        }

        public static IReadOnlyList<RoomCell> Cells(PlaceRoom room)
        {
            int fromX = room.CornerX;
            int fromZ = room.CornerZ;
            int toX = fromX + room.InnerWidth + 1;
            int toZ = fromZ + room.InnerDepth + 1;
            int doorX = fromX + 1 + (room.InnerWidth - 1) / 2;
            var cells = new List<RoomCell>();
            for (int x = fromX; x <= toX; x++)
            {
                for (int z = fromZ; z <= toZ; z++)
                {
                    bool onTheRing = x == fromX || x == toX || z == fromZ || z == toZ;
                    if (!onTheRing)
                        continue;
                    RoomPiece what = x == doorX && z == fromZ ? RoomPiece.Door : RoomPiece.Wall;
                    cells.Add(new RoomCell(what, x, z));
                }
            }
            return cells;
        }

        public static IReadOnlyList<RoomCell> ToPlace(IReadOnlyList<CheckedRoomCell> cells)
        {
            return cells.Where(cell => !cell.AlreadyStands).Select(cell => cell.Cell).ToList();
        }

        public static string? Refusal(RoomFacts facts)
        {
            List<CheckedRoomCell> blocked = facts.Cells.Where(cell => !cell.AlreadyStands && cell.Refusal != null).ToList();
            if (blocked.Count > 0)
            {
                string named = string.Join("; ", blocked.Take(MostBlockedCellsNamed).Select(CellRefusal));
                int notNamed = blocked.Count - MostBlockedCellsNamed;
                return notNamed > 0 ? named + "; and " + notNamed + " more cells of the room cannot take a blueprint" : named;
            }
            if (ToPlace(facts.Cells).Count == 0)
                return null;
            if (facts.NobodyCanConstruct)
                return "nobody in the colony can do Construction work, so nobody can build the room";
            if (facts.BestSkillLevel < facts.SkillNeeded)
                return "nobody in the colony has the Construction skill for the room: it needs " + facts.SkillNeeded + ", the best is " + facts.BestSkillLevel;
            List<MaterialCount> missing = facts.Materials.Where(material => material.OnMap < material.Needed).ToList();
            if (missing.Count == 0)
                return null;
            return "the room needs " + string.Join(" and ", missing.Select(material => material.Needed + " " + material.Label))
                + " and the map has " + string.Join(" and ", missing.Select(material => material.OnMap + " " + material.Label)) + " the colony can use";
        }

        public static string Placed(RoomFacts facts)
        {
            PlaceRoom room = facts.Room;
            string inner = Cell(room.CornerX + 1, room.CornerZ + 1) + " to " + Cell(room.CornerX + room.InnerWidth, room.CornerZ + room.InnerDepth);
            string roof = "once the walls and door stand, the game marks the room's roof and colonists build it as Construction work";
            IReadOnlyList<RoomCell> toPlace = ToPlace(facts.Cells);
            if (toPlace.Count == 0)
                return "the walls and door around the room with inner cells " + inner + " already stand or are planned; " + roof;

            var placed = new List<string>();
            int walls = toPlace.Count(cell => cell.What == RoomPiece.Wall);
            if (walls > 0)
                placed.Add(walls + (walls == 1 ? " wall" : " walls"));
            if (toPlace.Any(cell => cell.What == RoomPiece.Door))
                placed.Add("a door");
            RoomCell door = facts.Cells.Select(cell => cell.Cell).First(cell => cell.What == RoomPiece.Door);
            string needing = facts.Materials.Count == 0 ? "" : " needing " + string.Join(" and ", facts.Materials.Select(material => material.Needed + " " + material.Label));
            int standing = facts.Cells.Count(cell => cell.AlreadyStands);
            string kept = standing == 0 ? "" : "; " + standing + " of its cells already had a wall or door";
            string next = facts.NobodyHasConstructionOn ? "nobody has Construction work on yet; set_work turns it on" : "colonists build it as Construction work";
            return "placed blueprints for " + string.Join(" and ", placed) + " around a room with inner cells " + inner + ", door at " + Cell(door.X, door.Z)
                + needing + kept + "; " + next + "; " + roof;
        }

        private static bool IsAllowedSide(int side)
        {
            return side >= SmallestInnerSide && side <= LargestInnerSide;
        }

        private static string CellRefusal(CheckedRoomCell cell)
        {
            string reason = (cell.Refusal ?? "").Trim().TrimEnd('.');
            string place = "cannot place a " + (cell.Cell.What == RoomPiece.Door ? "door" : "wall") + " at " + Cell(cell.Cell.X, cell.Cell.Z);
            return reason.Length == 0 ? place : place + ": " + char.ToLowerInvariant(reason[0]) + reason.Substring(1);
        }

        private static string Cell(int x, int z)
        {
            return "(" + x + "," + z + ")";
        }
    }
}
