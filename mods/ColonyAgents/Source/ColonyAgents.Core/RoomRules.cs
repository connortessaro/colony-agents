using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum RoomPiece { Wall, Door }

    public sealed record RoomCell(RoomPiece What, int X, int Z);

    public sealed record RoomDoor(Facing Side, int? At = null);

    public sealed record RoomPlan(IReadOnlyList<RoomCell> Cells, IReadOnlyList<CellBox> Insides);

    public sealed record CheckedRoomCell(RoomCell Cell, bool AlreadyStands, string? Refusal);

    public abstract record RingSpot;

    public sealed record FreeRingSpot : RingSpot;

    public sealed record BuildingOnRing(string Label, string PluralLabel, CellBox Takes) : RingSpot;

    public sealed record UnbuildableRingSpot : RingSpot;

    public sealed record WallingIn(PlaceRoom Room, IReadOnlyList<BuildingOnRing> TakenIn);

    public sealed record RoomFacts(
        IReadOnlyList<CellBox> Insides,
        IReadOnlyList<CheckedRoomCell> Cells,
        bool NobodyCanConstruct,
        bool NobodyHasConstructionOn,
        int SkillNeeded,
        int BestSkillLevel,
        IReadOnlyList<MaterialCount> Materials)
    {
        public BlockedDoor? BlocksDoor { get; init; }

        public WallingIn? WallsIn { get; init; }
    }

    public static class RoomRules
    {
        public const int SmallestInnerSide = 3;
        public const int LargestInnerSide = 12;
        public const string DoorsHelp = "a side, north, east, south or west, each optionally followed by the door's position along that wall, such as east 2, north";
        private const int MostBlockedCellsNamed = 3;
        private const int MostWallInSteps = 2 * LargestInnerSide;

        public static string? ShapeRefusal(PlaceRoom room)
        {
            if (!IsAllowedSide(room.InnerWidth))
                return "a room's inner width must be " + SmallestInnerSide + " to " + LargestInnerSide + " cells, not " + room.InnerWidth;
            if (!IsAllowedSide(room.InnerDepth))
                return "a room's inner depth must be " + SmallestInnerSide + " to " + LargestInnerSide + " cells, not " + room.InnerDepth;
            foreach (RoomDoor door in room.Doors)
            {
                int wallLength = WallLength(room, door.Side);
                if (door.At is int at && (at < 1 || at > wallLength))
                    return "a door on the " + BuildTool.Word(door.Side) + " wall must be at 1 to " + wallLength + ", counted from its "
                        + (door.Side == Facing.North || door.Side == Facing.South ? "west" : "south") + " end, not " + at;
            }
            return null;
        }

        public static WallingIn? WallIn(PlaceRoom asked, Func<RoomCell, RingSpot> spotAt)
        {
            CellBox inside = Plan(asked).Insides.Single();
            var takenIn = new List<BuildingOnRing>();
            for (int step = 0; step <= MostWallInSteps; step++)
            {
                PlaceRoom room = RoomAround(asked, inside);
                if (ShapeRefusal(room) != null)
                    return null;
                var inTheWay = new List<BuildingOnRing>();
                foreach (RoomCell cell in Plan(room).Cells)
                {
                    switch (spotAt(cell))
                    {
                        case FreeRingSpot:
                            break;
                        case UnbuildableRingSpot:
                            return null;
                        case BuildingOnRing building when Contains(building.Takes, cell.X, cell.Z):
                            inTheWay.Add(building);
                            break;
                        case BuildingOnRing building:
                            throw new ArgumentException("the " + building.Label + " on the ring cell " + Cell(cell.X, cell.Z) + " takes " + building.Takes + ", which leaves that cell out", nameof(spotAt));
                        case var unknown:
                            throw new ArgumentOutOfRangeException(nameof(spotAt), unknown, "no case for this ring spot");
                    }
                }
                if (inTheWay.Count == 0)
                    return takenIn.Count == 0 ? null : new WallingIn(room, takenIn);
                foreach (BuildingOnRing building in inTheWay.Distinct())
                {
                    if (!takenIn.Contains(building))
                        takenIn.Add(building);
                    inside = Around(inside, building.Takes);
                }
            }
            throw new InvalidOperationException("walling in grew the room " + MostWallInSteps + " times, yet each step grows a side by at least one cell and no side may pass " + LargestInnerSide);
        }

        public static RoomPlan Plan(PlaceRoom room)
        {
            int fromX = room.CornerX;
            int fromZ = room.CornerZ;
            int toX = fromX + room.InnerWidth + 1;
            int toZ = fromZ + room.InnerDepth + 1;
            IReadOnlyList<RoomDoor> doors = room.Doors.Count == 0 ? new[] { new RoomDoor(Facing.South) } : room.Doors;
            HashSet<(int X, int Z)> doorCells = doors.Select(door => DoorCell(room, door)).ToHashSet();
            var cells = new List<RoomCell>();
            for (int x = fromX; x <= toX; x++)
            {
                for (int z = fromZ; z <= toZ; z++)
                {
                    bool onTheRing = x == fromX || x == toX || z == fromZ || z == toZ;
                    if (!onTheRing)
                        continue;
                    cells.Add(new RoomCell(doorCells.Contains((x, z)) ? RoomPiece.Door : RoomPiece.Wall, x, z));
                }
            }
            return new RoomPlan(cells, new[] { new CellBox(fromX + 1, fromZ + 1, toX - 1, toZ - 1) });
        }

        public static bool TryReadDoors(string text, out IReadOnlyList<RoomDoor> doors)
        {
            var read = new List<RoomDoor>();
            doors = read;
            foreach (string word in text.Split(new[] { ' ', ',', ';' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                if (BuildTool.TryReadFacing(word, out Facing side))
                    read.Add(new RoomDoor(side));
                else if (int.TryParse(word, out int at) && read.Count > 0 && read[^1].At == null)
                    read[^1] = read[^1] with { At = at };
                else
                    return false;
            }
            return read.Count > 0;
        }

        public static string DoorsText(IReadOnlyList<RoomDoor> doors)
        {
            return string.Join(" ", doors.Select(door => BuildTool.Word(door.Side) + (door.At is int at ? " " + at : "")));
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
                string cells = notNamed > 0 ? named + "; and " + notNamed + " more cells of the room cannot take a blueprint" : named;
                return facts.WallsIn == null ? cells : cells + "; " + BiggerRoom(facts.WallsIn);
            }
            if (facts.BlocksDoor != null)
                return DoorRules.Refusal(facts.BlocksDoor);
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
            string insides = JoinAnd(facts.Insides.Select(inside => Cell(inside.MinX, inside.MinZ) + " to " + Cell(inside.MaxX, inside.MaxZ)).ToList());
            bool oneRoom = facts.Insides.Count == 1;
            string roof = "once the walls and doors stand, the game marks the roof of each closed room and colonists build it as Construction work";
            IReadOnlyList<RoomCell> toPlace = ToPlace(facts.Cells);
            if (toPlace.Count == 0)
                return "the walls and doors around " + (oneRoom ? "the room" : facts.Insides.Count + " rooms") + " with inner cells " + insides + " already stand or are planned; " + roof;

            var placed = new List<string>();
            int walls = toPlace.Count(cell => cell.What == RoomPiece.Wall);
            int doors = toPlace.Count(cell => cell.What == RoomPiece.Door);
            if (walls > 0)
                placed.Add(walls + (walls == 1 ? " wall" : " walls"));
            if (doors > 0)
                placed.Add(doors == 1 ? "a door" : doors + " doors");
            List<RoomCell> allDoors = facts.Cells.Select(cell => cell.Cell).Where(cell => cell.What == RoomPiece.Door).ToList();
            string doorCells = (allDoors.Count == 1 ? "door at " : "doors at ") + JoinAnd(allDoors.Select(door => Cell(door.X, door.Z)).ToList());
            string needing = facts.Materials.Count == 0 ? "" : " needing " + string.Join(" and ", facts.Materials.Select(material => material.Needed + " " + material.Label));
            int standing = facts.Cells.Count(cell => cell.AlreadyStands);
            string kept = standing == 0 ? "" : "; " + standing + " of its cells already had a wall or door, which stay";
            string next = facts.NobodyHasConstructionOn ? "nobody has Construction work on yet; set_work_priority turns it on" : "colonists build it as Construction work";
            return "placed blueprints for " + string.Join(" and ", placed) + " around " + (oneRoom ? "a room" : facts.Insides.Count + " rooms") + " with inner cells " + insides + ", " + doorCells
                + needing + kept + "; " + next + "; " + roof;
        }

        private static string BiggerRoom(WallingIn walling)
        {
            List<string> takenIn = walling.TakenIn
                .GroupBy(building => (building.Label, building.PluralLabel))
                .Select(group => group.Count() == 1 ? "the " + group.Key.Label : "the " + group.Count() + " " + group.Key.PluralLabel)
                .ToList();
            return "a bigger room fits around " + JoinAnd(takenIn) + ": " + walling.Room.Line;
        }

        private static PlaceRoom RoomAround(PlaceRoom asked, CellBox inside)
        {
            var room = new PlaceRoom(inside.MinX - 1, inside.MinZ - 1, inside.MaxX - inside.MinX + 1, inside.MaxZ - inside.MinZ + 1);
            return room with
            {
                Doors = asked.Doors.Select(door => door.At is int at ? door with { At = WallStart(asked, door.Side) + at - WallStart(room, door.Side) } : door).ToList(),
            };
        }

        private static int WallStart(PlaceRoom room, Facing side)
        {
            return side == Facing.North || side == Facing.South ? room.CornerX : room.CornerZ;
        }

        private static CellBox Around(CellBox one, CellBox other)
        {
            return new CellBox(Math.Min(one.MinX, other.MinX), Math.Min(one.MinZ, other.MinZ), Math.Max(one.MaxX, other.MaxX), Math.Max(one.MaxZ, other.MaxZ));
        }

        private static bool Contains(CellBox box, int x, int z)
        {
            return x >= box.MinX && x <= box.MaxX && z >= box.MinZ && z <= box.MaxZ;
        }

        private static bool IsAllowedSide(int side)
        {
            return side >= SmallestInnerSide && side <= LargestInnerSide;
        }

        private static int WallLength(PlaceRoom room, Facing side)
        {
            return side == Facing.North || side == Facing.South ? room.InnerWidth : room.InnerDepth;
        }

        private static (int X, int Z) DoorCell(PlaceRoom room, RoomDoor door)
        {
            int at = door.At ?? 1 + (WallLength(room, door.Side) - 1) / 2;
            switch (door.Side)
            {
                case Facing.North: return (room.CornerX + at, room.CornerZ + room.InnerDepth + 1);
                case Facing.East: return (room.CornerX + room.InnerWidth + 1, room.CornerZ + at);
                case Facing.West: return (room.CornerX, room.CornerZ + at);
                default: return (room.CornerX + at, room.CornerZ);
            }
        }

        private static string JoinAnd(IReadOnlyList<string> parts)
        {
            return parts.Count <= 1 ? string.Join("", parts) : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1];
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
