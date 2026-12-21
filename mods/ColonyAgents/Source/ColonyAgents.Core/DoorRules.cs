using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record MapCell(int X, int Z);

    public sealed record BlockedDoor(MapCell Door, IReadOnlyList<MapCell> InTheWay);

    public static class DoorRules
    {
        public static BlockedDoor? FirstBlocked(
            IReadOnlyCollection<MapCell> wallsToPlace,
            IReadOnlyCollection<MapCell> doorsToPlace,
            Func<MapCell, bool> doorNow,
            Func<MapCell, bool> blockedNow)
        {
            HashSet<MapCell> newWalls = wallsToPlace.ToHashSet();
            bool BlockedAfter(MapCell cell) => newWalls.Contains(cell) || blockedNow(cell);

            IEnumerable<MapCell> doorsBesideNewWalls = wallsToPlace.SelectMany(Beside).Distinct().Where(doorNow);
            MapCell? doorClosedOff = doorsBesideNewWalls.FirstOrDefault(door => CanWalkThrough(door, blockedNow) && !CanWalkThrough(door, BlockedAfter));
            MapCell? newDoorWithNoWayThrough = doorsToPlace.FirstOrDefault(door => !CanWalkThrough(door, BlockedAfter));
            MapCell? blocked = doorClosedOff ?? newDoorWithNoWayThrough;
            return blocked == null ? null : new BlockedDoor(blocked, InTheWay(blocked, BlockedAfter));
        }

        public static string Refusal(BlockedDoor blocked)
        {
            string cells = string.Join(" and ", blocked.InTheWay.Select(Cell));
            return "this would block the door at " + Cell(blocked.Door) + ": " + cells + " beside it would be impassable, so nobody could walk through the door";
        }

        private static bool CanWalkThrough(MapCell door, Func<MapCell, bool> blocked)
        {
            bool northToSouth = !blocked(North(door)) && !blocked(South(door));
            bool eastToWest = !blocked(East(door)) && !blocked(West(door));
            return northToSouth || eastToWest;
        }

        private static IReadOnlyList<MapCell> InTheWay(MapCell door, Func<MapCell, bool> blocked)
        {
            bool wallRunsEastWest = blocked(East(door)) && blocked(West(door));
            bool wallRunsNorthSouth = blocked(North(door)) && blocked(South(door));
            IEnumerable<MapCell> sides = wallRunsEastWest == wallRunsNorthSouth
                ? Beside(door)
                : wallRunsEastWest ? new[] { North(door), South(door) } : new[] { East(door), West(door) };
            return sides.Where(blocked).ToList();
        }

        private static IEnumerable<MapCell> Beside(MapCell cell)
        {
            return new[] { North(cell), South(cell), East(cell), West(cell) };
        }

        private static MapCell North(MapCell cell) => cell with { Z = cell.Z + 1 };

        private static MapCell South(MapCell cell) => cell with { Z = cell.Z - 1 };

        private static MapCell East(MapCell cell) => cell with { X = cell.X + 1 };

        private static MapCell West(MapCell cell) => cell with { X = cell.X - 1 };

        private static string Cell(MapCell cell)
        {
            return "(" + cell.X + "," + cell.Z + ")";
        }
    }
}
