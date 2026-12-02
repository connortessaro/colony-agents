using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public sealed class MapPawnMark
    {
        public string Mark = "@";
        public string Id = "";
        public int X;
        public int Z;
        public bool Drafted;
    }

    public sealed class MapDoor
    {
        public string Id = "";
        public int X;
        public int Z;
        public int InsideX = -1;
        public int InsideZ = -1;
        public int OutsideX = -1;
        public int OutsideZ = -1;
        public bool ForbiddenToColonists;
    }

    public sealed class MapTrap
    {
        public string Id = "";
        public int X;
        public int Z;
        public bool OnColonistPath;
    }

    // The base marks come from the game reader: # wall, D door, ^ trap,
    // b bed, F fire, . ground. Pawn marks win over base marks.
    public static class MapDraw
    {
        public static Json Draw(
            Dictionary<string, string> baseMarks,
            int firstX, int topZ, int width, int height,
            List<MapPawnMark> pawns,
            List<MapDoor> doors,
            List<MapTrap> traps)
        {
            var pawnByCell = new Dictionary<string, MapPawnMark>();
            foreach (MapPawnMark pawn in pawns)
            {
                pawnByCell[pawn.X + "," + pawn.Z] = pawn;
            }

            var rows = new List<Json>();
            var rowTexts = new List<string>();
            for (int row = 0; row < height; row++)
            {
                var chars = new char[width];
                for (int column = 0; column < width; column++)
                {
                    int x = firstX + column;
                    int z = topZ + row;
                    char mark = baseMarks.TryGetValue(x + "," + z, out string? baseMark) ? baseMark[0] : ' ';
                    if (pawnByCell.TryGetValue(x + "," + z, out MapPawnMark? pawn))
                    {
                        mark = pawn.Mark[0];
                    }
                    chars[column] = mark;
                }
                rowTexts.Add(new string(chars));
                rows.Add(Json.Object(("z", topZ + row), ("row", rowTexts[rowTexts.Count - 1])));
            }

            return Json.Object(
                ("rows", Json.List(rows)),
                ("rowStrings", Json.TextList(rowTexts)),
                ("firstX", firstX),
                ("topZ", topZ),
                ("legend", Json.Object(
                    ("#", "wall"),
                    ("D", "door"),
                    ("^", "own trap"),
                    ("@", "colonist"),
                    ("!", "hostile"),
                    ("&", "animal"),
                    ("F", "fire"),
                    ("b", "bed"))),
                ("pawns", Json.List(pawns.Select(pawn => Json.Object(
                    ("mark", pawn.Mark),
                    ("id", pawn.Id),
                    ("x", pawn.X),
                    ("z", pawn.Z),
                    ("drafted", pawn.Drafted))))),
                ("doors", Json.List(doors.Select(door => Json.Object(
                    ("id", door.Id),
                    ("x", door.X),
                    ("z", door.Z),
                    ("inside", door.InsideX < 0 ? Json.Null : Json.Object(("x", door.InsideX), ("z", door.InsideZ))),
                    ("outside", door.OutsideX < 0 ? Json.Null : Json.Object(("x", door.OutsideX), ("z", door.OutsideZ))),
                    ("forbiddenToColonists", door.ForbiddenToColonists))))),
                ("traps", Json.List(traps.Select(trap => Json.Object(
                    ("id", trap.Id),
                    ("x", trap.X),
                    ("z", trap.Z),
                    ("onColonistPath", trap.OnColonistPath))))));
        }
    }
}
