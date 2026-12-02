using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimBridgeServer.Sdk;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace ColonyTools
{
    public partial class ColonyBridgeTools
    {
        private const int SlowGroundCost = 10;
        private const int FarEdge = 9999;

        private static readonly Dictionary<string, TraverseMode> PathModes = new Dictionary<string, TraverseMode>
        {
            { "doors", TraverseMode.PassDoors },
            { "walls", TraverseMode.PassAllDestroyableThings },
            { "normal", TraverseMode.NoPassClosedDoors }
        };

        [Tool(
            "colony/map_grid",
            Description = "Read a rectangle of the current map as one character per cell, plus every visible pawn with its kind, job, lord and remaining walking route.",
            ResultDescription = "Returns success, message, mapWidth, mapHeight, the clamped minX, minZ, maxX, maxZ, rows and pawns. rows[0] is maxZ (north at top); rows[i][j] is cell (minX+j, maxZ-i). Cell characters: space fogged, ! fire, + door, % natural rock, # other wall or impassable building, ~ impassable terrain, x trap, T tree, = passable building, , slow ground, . open ground. Each pawn has name, kind (colonist, prisoner, hostile, animal, neutral), x, z, downed, drafted, mentalState, job, lordJob, lordToil, destination ({x,z} or null) and path ([[x,z],...], the cells still to walk, nearest first).")]
        public static object MapGrid(
            [ToolParameter(Description = "West edge of the rectangle. Clamped to the map.", DefaultValue = 0)] int minX = 0,
            [ToolParameter(Description = "South edge of the rectangle. Clamped to the map.", DefaultValue = 0)] int minZ = 0,
            [ToolParameter(Description = "East edge of the rectangle. Clamped to the map.", DefaultValue = FarEdge)] int maxX = FarEdge,
            [ToolParameter(Description = "North edge of the rectangle. Clamped to the map.", DefaultValue = FarEdge)] int maxZ = FarEdge)
        {
            if (Current.Game == null)
                return Failure("No game is loaded.");
            var map = Find.CurrentMap;
            if (map == null)
                return Failure("No map is open.");

            minX = Clamp(minX, map.Size.x);
            maxX = Clamp(maxX, map.Size.x);
            minZ = Clamp(minZ, map.Size.z);
            maxZ = Clamp(maxZ, map.Size.z);
            if (minX > maxX || minZ > maxZ)
                return Failure($"Empty rectangle after clamping to the {map.Size.x}x{map.Size.z} map: x {minX}..{maxX}, z {minZ}..{maxZ}.");

            var rows = new List<string>();
            for (var z = maxZ; z >= minZ; z--)
            {
                var row = new StringBuilder(maxX - minX + 1);
                for (var x = minX; x <= maxX; x++)
                    row.Append(CellSymbol(map, new IntVec3(x, 0, z)));
                rows.Add(row.ToString());
            }

            var pawns = map.mapPawns.AllPawnsSpawned
                .Where(pawn => !pawn.Position.Fogged(map))
                .Select(DescribeMapPawn)
                .ToList();

            return new
            {
                success = true,
                message = $"Map x {minX}..{maxX}, z {minZ}..{maxZ} with {pawns.Count} visible pawn(s).",
                mapWidth = map.Size.x,
                mapHeight = map.Size.z,
                minX,
                minZ,
                maxX,
                maxZ,
                rows,
                pawns
            };
        }

        [Tool(
            "colony/find_path",
            Description = "Ask the game's path finder for the walking route between two cells, as a pawn with no special abilities would walk it.",
            ResultDescription = "Returns success, message, found, cost and cells ([[x,z],...] from start to end). found is false when no route exists.")]
        public static object FindPath(
            [ToolParameter(Description = "Start cell x.", Required = true)] int fromX,
            [ToolParameter(Description = "Start cell z.", Required = true)] int fromZ,
            [ToolParameter(Description = "End cell x.", Required = true)] int toX,
            [ToolParameter(Description = "End cell z.", Required = true)] int toZ,
            [ToolParameter(Description = "doors (default): walks through doors and bashes locked ones, as raiders do. walls: breaks through anything destroyable, as sappers and breachers do. normal: stops at closed doors.", DefaultValue = "doors")] string mode = "doors")
        {
            if (Current.Game == null)
                return Failure("No game is loaded.");
            var map = Find.CurrentMap;
            if (map == null)
                return Failure("No map is open.");

            var modeName = (mode ?? "doors").Trim().ToLowerInvariant();
            if (!PathModes.TryGetValue(modeName, out var traverseMode))
                return Failure($"Unknown mode '{mode}'. Valid modes: {string.Join(", ", PathModes.Keys)}.");

            var start = new IntVec3(fromX, 0, fromZ);
            var end = new IntVec3(toX, 0, toZ);
            if (!start.InBounds(map) || !end.InBounds(map))
                return Failure($"Both cells must be on the {map.Size.x}x{map.Size.z} map (x 0..{map.Size.x - 1}, z 0..{map.Size.z - 1}). Got ({fromX},{fromZ}) to ({toX},{toZ}).");

            var traverseParms = TraverseParms.For(traverseMode, Danger.Deadly, canBashDoors: traverseMode == TraverseMode.PassDoors);
            var path = map.pathFinder.FindPathNow(start, end, traverseParms);
            var found = path.Found;
            var cost = found ? (int)path.TotalCost : 0;
            var cells = found ? CellsFromStartToEnd(path, path.NodesReversed.Count) : new List<int[]>();
            path.Dispose();

            return new
            {
                success = true,
                message = found
                    ? $"Route of {cells.Count} cells, cost {cost}, mode {modeName}."
                    : $"No route from ({fromX},{fromZ}) to ({toX},{toZ}) with mode {modeName}.",
                found,
                cost,
                cells
            };
        }

        private static char CellSymbol(Map map, IntVec3 cell)
        {
            if (cell.Fogged(map))
                return ' ';
            if (cell.ContainsStaticFire(map))
                return '!';
            var edifice = cell.GetEdifice(map);
            if (edifice is Building_Door)
                return '+';
            if (edifice != null && edifice.def.passability == Traversability.Impassable)
                return edifice.def.building != null && edifice.def.building.isNaturalRock ? '%' : '#';
            if (cell.GetTerrain(map).passability == Traversability.Impassable)
                return '~';
            if (cell.GetThingList(map).Any(thing => thing is Building_Trap))
                return 'x';
            var plant = cell.GetPlant(map);
            if (plant != null && plant.def.plant != null && plant.def.plant.IsTree)
                return 'T';
            if (edifice != null)
                return '=';
            if (map.pathing.Normal.pathGrid.Cost(cell) >= SlowGroundCost)
                return ',';
            return '.';
        }

        private static object DescribeMapPawn(Pawn pawn)
        {
            var lord = pawn.GetLord();
            var pather = pawn.pather;
            var moving = pather != null && pather.Moving;
            var route = moving && pather.curPath != null && pather.curPath.Found
                ? CellsFromStartToEnd(pather.curPath, pather.curPath.NodesLeftCount)
                : new List<int[]>();

            return new
            {
                name = pawn.LabelShort,
                kind = PawnKind(pawn),
                x = pawn.Position.x,
                z = pawn.Position.z,
                downed = pawn.Downed,
                drafted = pawn.Drafted,
                mentalState = pawn.MentalStateDef?.defName,
                job = pawn.jobs?.curDriver?.GetReport(),
                lordJob = lord?.LordJob?.GetType().Name,
                lordToil = lord?.CurLordToil?.GetType().Name,
                destination = moving ? new { x = pather.Destination.Cell.x, z = pather.Destination.Cell.z } : null,
                path = route
            };
        }

        private static string PawnKind(Pawn pawn)
        {
            if (pawn.IsColonist)
                return "colonist";
            if (pawn.IsPrisonerOfColony)
                return "prisoner";
            if (pawn.HostileTo(Faction.OfPlayer))
                return "hostile";
            if (pawn.RaceProps.Animal)
                return "animal";
            return "neutral";
        }

        private static List<int[]> CellsFromStartToEnd(PawnPath path, int nodesToKeep)
        {
            var cells = new List<int[]>(nodesToKeep);
            for (var index = nodesToKeep - 1; index >= 0; index--)
            {
                var node = path.NodesReversed[index];
                cells.Add(new[] { node.x, node.z });
            }
            return cells;
        }

        private static int Clamp(int value, int size)
        {
            if (value < 0)
                return 0;
            if (value > size - 1)
                return size - 1;
            return value;
        }
    }
}
