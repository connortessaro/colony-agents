using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace AgentBridge.Game
{
    public static class MapTools
    {
        private static readonly Dictionary<string, TraverseMode> TraverseModeByPathMode = new Dictionary<string, TraverseMode>
        {
            ["normal"] = TraverseMode.NoPassClosedDoors,
            ["doors"] = TraverseMode.PassDoors,
            ["walls"] = TraverseMode.PassAllDestroyableThings,
        };

        public static ToolResult MapGrid(Json arguments)
        {
            Map? map = Find.CurrentMap;
            if (map == null)
            {
                return NoMap();
            }
            MapRect? rect = MapRect.Clamp(
                arguments.NumberOrNull("minX"), arguments.NumberOrNull("minZ"),
                arguments.NumberOrNull("maxX"), arguments.NumberOrNull("maxZ"),
                map.Size.x, map.Size.z, out Refusal? refusal);
            if (rect == null)
            {
                return ToolResult.Refused(refusal!);
            }
            var seen = new MapGridSeen
            {
                MapWidth = map.Size.x,
                MapHeight = map.Size.z,
                Rect = rect,
                Rows = rect.RowsNorthFirst((x, z) => ReadCell(map, new IntVec3(x, 0, z))),
                Pawns = map.mapPawns.AllPawnsSpawned.Where(pawn => !pawn.Position.Fogged(map)).Select(ReadPawn).ToList(),
            };
            ReadDoorsAndTraps(map, rect, seen.Doors, seen.Traps);
            return ToolResult.Done(MapGridReply.ToJson(seen));
        }

        public static ToolResult FindPath(Json arguments)
        {
            Map? map = Find.CurrentMap;
            if (map == null)
            {
                return NoMap();
            }
            string mode = arguments.TextOrNull("mode") ?? "normal";
            IntVec3 start = CellArgument(arguments, "fromX", "fromZ");
            IntVec3 end = CellArgument(arguments, "toX", "toZ");
            if (!start.InBounds(map) || !end.InBounds(map))
            {
                return ToolResult.Refused(OutsideMap(map, "(" + start.x + ", " + start.z + ") to (" + end.x + ", " + end.z + ")"));
            }
            TraverseMode traverseMode = TraverseModeByPathMode[mode];
            TraverseParms traverseParms = TraverseParms.For(traverseMode, Danger.Deadly, canBashDoors: traverseMode == TraverseMode.PassDoors);
            using (PawnPath path = map.pathFinder.FindPathNow(start, end, traverseParms))
            {
                List<Cell> cells = path.Found ? CellsFromStartToEnd(path, path.NodesReversed.Count) : new List<Cell>();
                List<TrapOnRoute> traps = Routes.TrapsOnRoute(cells, new Cell(start.x, start.z), TrapIdsOnCells(map, cells));
                return ToolResult.Done(Routes.FindPathReply(mode, path.Found, path.TotalCost, cells, traps));
            }
        }

        public static IntVec3 CellArgument(Json arguments, string xName, string zName)
        {
            return new IntVec3((int)arguments.Get(xName)!.AsNumber, 0, (int)arguments.Get(zName)!.AsNumber);
        }

        public static Refusal OutsideMap(Map map, string cells)
        {
            return new Refusal(
                RefusalCode.OutOfRange,
                cells + " is outside the " + map.Size.x + "x" + map.Size.z + " map.",
                "Send x from 0 to " + (map.Size.x - 1) + " and z from 0 to " + (map.Size.z - 1) + ".");
        }

        public static ToolResult NoMap()
        {
            return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No map is loaded.", "Load a save first."));
        }

        public static List<Cell> CellsFromStartToEnd(PawnPath path, int nodesToKeep)
        {
            var cells = new List<Cell>(nodesToKeep);
            for (int index = nodesToKeep - 1; index >= 0; index--)
            {
                IntVec3 node = path.NodesReversed[index];
                cells.Add(new Cell(node.x, node.z));
            }
            return cells;
        }

        public static Dictionary<(int X, int Z), string> TrapIdsOnCells(Map map, IEnumerable<Cell> cells)
        {
            var trapIdByCell = new Dictionary<(int X, int Z), string>();
            foreach (Cell cell in cells)
            {
                Thing? trap = new IntVec3(cell.X, 0, cell.Z).GetThingList(map).FirstOrDefault(thing => thing is Building_Trap);
                if (trap != null)
                {
                    trapIdByCell[(cell.X, cell.Z)] = trap.ThingID;
                }
            }
            return trapIdByCell;
        }

        private static CellSeen ReadCell(Map map, IntVec3 cell)
        {
            Building? edifice = cell.GetEdifice(map);
            Plant? plant = cell.GetPlant(map);
            return new CellSeen
            {
                Fogged = cell.Fogged(map),
                Fire = cell.ContainsStaticFire(map),
                Door = edifice is Building_Door,
                ImpassableBuilding = edifice != null && edifice.def.passability == Traversability.Impassable,
                NaturalRock = edifice?.def.building?.isNaturalRock == true,
                ImpassableTerrain = cell.GetTerrain(map).passability == Traversability.Impassable,
                Trap = cell.GetThingList(map).Any(thing => thing is Building_Trap),
                Tree = plant?.def.plant?.IsTree == true,
                Building = edifice != null,
                PathCost = map.pathing.Normal.pathGrid.Cost(cell),
            };
        }

        private static MapPawnSeen ReadPawn(Pawn pawn)
        {
            Lord? lord = pawn.GetLord();
            var seen = new MapPawnSeen
            {
                Id = Readers.PawnId(pawn),
                Name = pawn.LabelShort,
                IsColonist = pawn.IsColonist,
                IsPrisonerOfColony = pawn.IsPrisonerOfColony,
                HostileToPlayer = pawn.HostileTo(Faction.OfPlayer),
                IsAnimal = pawn.RaceProps.Animal,
                X = pawn.Position.x,
                Z = pawn.Position.z,
                Downed = pawn.Downed,
                Drafted = pawn.Drafted,
                MentalState = pawn.MentalStateDef?.defName,
                Job = pawn.jobs?.curDriver?.GetReport(),
                LordJob = lord?.LordJob?.GetType().Name,
                LordToil = lord?.CurLordToil?.GetType().Name,
            };
            Pawn_PathFollower? pather = pawn.pather;
            if (pather != null && pather.Moving)
            {
                seen.Destination = new Cell(pather.Destination.Cell.x, pather.Destination.Cell.z);
                if (pather.curPath != null && pather.curPath.Found)
                {
                    seen.Path = CellsFromStartToEnd(pather.curPath, pather.curPath.NodesLeftCount);
                }
            }
            return seen;
        }

        private static void ReadDoorsAndTraps(Map map, MapRect rect, List<MapDoor> doors, List<MapTrap> traps)
        {
            var doorCells = new HashSet<(int X, int Z)>();
            foreach (Thing thing in map.listerThings.AllThings)
            {
                IntVec3 cell = thing.Position;
                if (cell.x < rect.MinX || cell.x > rect.MaxX || cell.z < rect.MinZ || cell.z > rect.MaxZ || cell.Fogged(map))
                {
                    continue;
                }
                if (thing is Building_Door door)
                {
                    doorCells.Add((cell.x, cell.z));
                    doors.Add(new MapDoor
                    {
                        Id = door.ThingID,
                        X = cell.x,
                        Z = cell.z,
                        Inside = DoorSide(map, cell, inside: true),
                        Outside = DoorSide(map, cell, inside: false),
                        ForbiddenToColonists = door.IsForbidden(Faction.OfPlayer),
                    });
                }
                else if (thing is Building_Trap)
                {
                    traps.Add(new MapTrap { Id = thing.ThingID, X = cell.x, Z = cell.z });
                }
            }
            foreach (MapTrap trap in traps)
            {
                trap.NextToDoor = NeighborCells(trap.X, trap.Z).Any(doorCells.Contains);
            }
        }

        private static Cell? DoorSide(Map map, IntVec3 doorCell, bool inside)
        {
            foreach ((int x, int z) in NeighborCells(doorCell.x, doorCell.z))
            {
                Region region = map.regionGrid.GetRegionAt_NoRebuild_InvalidAllowed(new IntVec3(x, 0, z));
                if (region == null)
                {
                    continue;
                }
                Room? room = region.Room;
                bool looksInside = room != null && !room.PsychologicallyOutdoors;
                if (looksInside == inside)
                {
                    return new Cell(x, z);
                }
            }
            return null;
        }

        private static IEnumerable<(int X, int Z)> NeighborCells(int x, int z)
        {
            yield return (x + 1, z);
            yield return (x - 1, z);
            yield return (x, z + 1);
            yield return (x, z - 1);
        }
    }
}
