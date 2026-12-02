using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AgentBridge.Core
{
    public struct CellSeen
    {
        public bool Fogged;
        public bool Fire;
        public bool Door;
        public bool ImpassableBuilding;
        public bool NaturalRock;
        public bool ImpassableTerrain;
        public bool Trap;
        public bool Tree;
        public bool Building;
        public int PathCost;
    }

    public sealed class CellRule
    {
        public CellRule(char symbol, string meaning, Func<CellSeen, bool> matches)
        {
            Symbol = symbol;
            Meaning = meaning;
            Matches = matches;
        }

        public char Symbol { get; }

        public string Meaning { get; }

        public Func<CellSeen, bool> Matches { get; }
    }

    public static class CellClassifier
    {
        public const int SlowGroundCost = 10;

        public static readonly IReadOnlyList<CellRule> Rules = new[]
        {
            new CellRule(' ', "fogged", cell => cell.Fogged),
            new CellRule('!', "fire", cell => cell.Fire),
            new CellRule('+', "door", cell => cell.Door),
            new CellRule('%', "natural rock", cell => cell.ImpassableBuilding && cell.NaturalRock),
            new CellRule('#', "wall or other impassable building", cell => cell.ImpassableBuilding),
            new CellRule('~', "impassable terrain", cell => cell.ImpassableTerrain),
            new CellRule('x', "trap", cell => cell.Trap),
            new CellRule('T', "tree", cell => cell.Tree),
            new CellRule('=', "passable building", cell => cell.Building),
            new CellRule(',', "slow ground", cell => cell.PathCost >= SlowGroundCost),
            new CellRule('.', "open ground", cell => true),
        };

        public static char Symbol(CellSeen cell) => Rules.First(rule => rule.Matches(cell)).Symbol;

        public static Json Legend()
        {
            return Json.Object(Rules.Select(rule => (rule.Symbol.ToString(), (Json)rule.Meaning)).ToArray());
        }
    }

    public sealed class MapRect
    {
        public int MinX;
        public int MinZ;
        public int MaxX;
        public int MaxZ;

        public static MapRect? Clamp(double? minX, double? minZ, double? maxX, double? maxZ, int mapWidth, int mapHeight, out Refusal? refusal)
        {
            var rect = new MapRect
            {
                MinX = ClampToSize(minX ?? 0, mapWidth),
                MinZ = ClampToSize(minZ ?? 0, mapHeight),
                MaxX = ClampToSize(maxX ?? mapWidth - 1, mapWidth),
                MaxZ = ClampToSize(maxZ ?? mapHeight - 1, mapHeight),
            };
            if (rect.MinX > rect.MaxX || rect.MinZ > rect.MaxZ)
            {
                refusal = new Refusal(
                    RefusalCode.OutOfRange,
                    "The rectangle is empty after clamping to the " + mapWidth + "x" + mapHeight + " map: x " + rect.MinX + ".." + rect.MaxX + ", z " + rect.MinZ + ".." + rect.MaxZ + ".",
                    "Send minX at most maxX and minZ at most maxZ.");
                return null;
            }
            refusal = null;
            return rect;
        }

        public List<string> RowsNorthFirst(Func<int, int, CellSeen> readCell)
        {
            var rows = new List<string>();
            for (int z = MaxZ; z >= MinZ; z--)
            {
                var row = new StringBuilder(MaxX - MinX + 1);
                for (int x = MinX; x <= MaxX; x++)
                {
                    row.Append(CellClassifier.Symbol(readCell(x, z)));
                }
                rows.Add(row.ToString());
            }
            return rows;
        }

        private static int ClampToSize(double value, int size)
        {
            return Math.Max(0, Math.Min((int)value, size - 1));
        }
    }

    public sealed class MapPawnSeen
    {
        public string Id = "";
        public string Name = "";
        public bool IsColonist;
        public bool IsPrisonerOfColony;
        public bool HostileToPlayer;
        public bool IsAnimal;
        public int X;
        public int Z;
        public bool Downed;
        public bool Drafted;
        public string? MentalState;
        public string? Job;
        public string? LordJob;
        public string? LordToil;
        public Cell? Destination;
        public List<Cell> Path = new List<Cell>();
    }

    public struct Cell
    {
        public Cell(int x, int z)
        {
            X = x;
            Z = z;
        }

        public int X { get; }

        public int Z { get; }

        public Json ToPair() => Json.List(X, Z);

        public Json ToObject() => Json.Object(("x", X), ("z", Z));
    }

    public static class PawnKinds
    {
        private static readonly (string Kind, Func<MapPawnSeen, bool> Matches)[] Rules =
        {
            ("colonist", pawn => pawn.IsColonist),
            ("prisoner", pawn => pawn.IsPrisonerOfColony),
            ("hostile", pawn => pawn.HostileToPlayer),
            ("animal", pawn => pawn.IsAnimal),
            ("neutral", pawn => true),
        };

        public static string Kind(MapPawnSeen pawn) => Rules.First(rule => rule.Matches(pawn)).Kind;
    }

    public sealed class MapDoor
    {
        public string Id = "";
        public int X;
        public int Z;
        public Cell? Inside;
        public Cell? Outside;
        public bool ForbiddenToColonists;
    }

    public sealed class MapTrap
    {
        public string Id = "";
        public int X;
        public int Z;
        public bool NextToDoor;
    }

    public sealed class MapGridSeen
    {
        public int MapWidth;
        public int MapHeight;
        public MapRect Rect = new MapRect();
        public List<string> Rows = new List<string>();
        public List<MapPawnSeen> Pawns = new List<MapPawnSeen>();
        public List<MapDoor> Doors = new List<MapDoor>();
        public List<MapTrap> Traps = new List<MapTrap>();
    }

    public static class MapGridReply
    {
        public static Json ToJson(MapGridSeen seen)
        {
            return Json.Object(
                ("mapWidth", seen.MapWidth),
                ("mapHeight", seen.MapHeight),
                ("minX", seen.Rect.MinX),
                ("minZ", seen.Rect.MinZ),
                ("maxX", seen.Rect.MaxX),
                ("maxZ", seen.Rect.MaxZ),
                ("rows", Json.TextList(seen.Rows)),
                ("legend", CellClassifier.Legend()),
                ("pawns", Json.List(seen.Pawns.Select(Pawn))),
                ("doors", Json.List(seen.Doors.Select(Door))),
                ("traps", Json.List(seen.Traps.Select(Trap))));
        }

        private static Json Pawn(MapPawnSeen pawn)
        {
            return Json.Object(
                ("id", pawn.Id),
                ("name", pawn.Name),
                ("kind", PawnKinds.Kind(pawn)),
                ("x", pawn.X),
                ("z", pawn.Z),
                ("downed", pawn.Downed),
                ("drafted", pawn.Drafted),
                ("mentalState", pawn.MentalState),
                ("job", pawn.Job),
                ("lordJob", pawn.LordJob),
                ("lordToil", pawn.LordToil),
                ("destination", pawn.Destination.HasValue ? pawn.Destination.Value.ToObject() : Json.Null),
                ("path", Routes.CellsJson(pawn.Path)));
        }

        private static Json Door(MapDoor door)
        {
            return Json.Object(
                ("id", door.Id),
                ("x", door.X),
                ("z", door.Z),
                ("inside", door.Inside.HasValue ? door.Inside.Value.ToObject() : Json.Null),
                ("outside", door.Outside.HasValue ? door.Outside.Value.ToObject() : Json.Null),
                ("forbiddenToColonists", door.ForbiddenToColonists));
        }

        private static Json Trap(MapTrap trap)
        {
            return Json.Object(
                ("id", trap.Id),
                ("x", trap.X),
                ("z", trap.Z),
                ("nextToDoor", trap.NextToDoor));
        }
    }

    public sealed class TrapOnRoute
    {
        public string Id = "";
        public int X;
        public int Z;
        public int Step;
    }

    public static class Routes
    {
        public static readonly IReadOnlyList<string> PathModes = new[] { "normal", "doors", "walls" };

        public static Json CellsJson(IEnumerable<Cell> cells) => Json.List(cells.Select(cell => cell.ToPair()));

        public static List<TrapOnRoute> TrapsOnRoute(IReadOnlyList<Cell> route, Cell start, IReadOnlyDictionary<(int X, int Z), string> trapIdByCell)
        {
            var found = new List<TrapOnRoute>();
            int step = 0;
            foreach (Cell cell in route)
            {
                if (cell.X == start.X && cell.Z == start.Z)
                {
                    continue;
                }
                step++;
                if (trapIdByCell.TryGetValue((cell.X, cell.Z), out string? trapId))
                {
                    found.Add(new TrapOnRoute { Id = trapId, X = cell.X, Z = cell.Z, Step = step });
                }
            }
            return found;
        }

        public static Json TrapsJson(IEnumerable<TrapOnRoute> traps)
        {
            return Json.List(traps.Select(trap => Json.Object(("id", trap.Id), ("x", trap.X), ("z", trap.Z), ("step", trap.Step))));
        }

        public static Json FindPathReply(string mode, bool found, double cost, IReadOnlyList<Cell> cells, IReadOnlyList<TrapOnRoute> traps)
        {
            return Json.Object(
                ("mode", mode),
                ("found", found),
                ("cost", found ? (int)cost : 0),
                ("cells", CellsJson(cells)),
                ("trapsOnPath", TrapsJson(traps)));
        }
    }
}
