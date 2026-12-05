using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum PenPiece { Fence, Gate }

    public sealed record PenCell(PenPiece What, int X, int Z);

    public sealed record PenPlan(IReadOnlyList<PenCell> Cells, CellSpan Inside, int MarkerX, int MarkerZ);

    public sealed record CheckedPenCell(PenCell Cell, bool AlreadyStands, string? Refusal);

    public sealed record PenFacts(
        CellSpan Inside,
        IReadOnlyList<CheckedPenCell> Cells,
        int MarkerX,
        int MarkerZ,
        bool MarkerStands,
        string? MarkerRefusal,
        bool NobodyCanConstruct,
        bool NobodyHasConstructionOn,
        IReadOnlyList<MaterialCount> Materials);

    public static class PenRules
    {
        public const int SmallestInnerSide = 3;
        public const int LargestInnerSide = 30;
        private const int MostBlockedCellsNamed = 3;

        public static string? ShapeRefusal(PlacePen pen)
        {
            if (pen.InnerWidth < SmallestInnerSide || pen.InnerWidth > LargestInnerSide)
                return "a pen's inner width must be " + SmallestInnerSide + " to " + LargestInnerSide + " cells, not " + pen.InnerWidth;
            if (pen.InnerDepth < SmallestInnerSide || pen.InnerDepth > LargestInnerSide)
                return "a pen's inner depth must be " + SmallestInnerSide + " to " + LargestInnerSide + " cells, not " + pen.InnerDepth;
            int fenceLength = pen.Gate.Side == Facing.North || pen.Gate.Side == Facing.South ? pen.InnerWidth : pen.InnerDepth;
            if (pen.Gate.At is int at && (at < 1 || at > fenceLength))
                return "a gate on the " + BuildTool.Word(pen.Gate.Side) + " fence must be at 1 to " + fenceLength + ", not " + at;
            return null;
        }

        public static PenPlan Plan(PlacePen pen)
        {
            RoomPlan ring = RoomRules.Plan(new PlaceRoom(pen.CornerX, pen.CornerZ, pen.InnerWidth, pen.InnerDepth) { Doors = new[] { pen.Gate } });
            List<PenCell> cells = ring.Cells.Select(cell => new PenCell(cell.What == RoomPiece.Door ? PenPiece.Gate : PenPiece.Fence, cell.X, cell.Z)).ToList();
            CellSpan inside = ring.Insides[0];
            return new PenPlan(cells, inside, inside.FromX + (inside.ToX - inside.FromX) / 2, inside.FromZ + (inside.ToZ - inside.FromZ) / 2);
        }

        public static IReadOnlyList<PenCell> ToPlace(IReadOnlyList<CheckedPenCell> cells)
        {
            return cells.Where(cell => !cell.AlreadyStands).Select(cell => cell.Cell).ToList();
        }

        public static string? Refusal(PenFacts facts)
        {
            List<CheckedPenCell> blocked = facts.Cells.Where(cell => !cell.AlreadyStands && cell.Refusal != null).ToList();
            if (blocked.Count > 0)
            {
                string named = string.Join("; ", blocked.Take(MostBlockedCellsNamed).Select(cell => CannotPlace(cell.Cell.What == PenPiece.Gate ? "fence gate" : "fence", cell.Cell.X, cell.Cell.Z, cell.Refusal!)));
                int notNamed = blocked.Count - MostBlockedCellsNamed;
                return notNamed > 0 ? named + "; and " + notNamed + " more cells of the fence cannot take a blueprint" : named;
            }
            if (!facts.MarkerStands && facts.MarkerRefusal != null)
                return CannotPlace("pen marker", facts.MarkerX, facts.MarkerZ, facts.MarkerRefusal);
            if (ToPlace(facts.Cells).Count == 0 && facts.MarkerStands)
                return null;
            if (facts.NobodyCanConstruct)
                return "nobody in the colony can do Construction work, so nobody can build the pen";
            List<MaterialCount> missing = facts.Materials.Where(material => material.OnMap < material.Needed).ToList();
            if (missing.Count == 0)
                return null;
            return "the pen needs " + string.Join(" and ", missing.Select(material => material.Needed + " " + material.Label))
                + " and the map has " + string.Join(" and ", missing.Select(material => material.OnMap + " " + material.Label)) + " the colony can use";
        }

        public static string Placed(PenFacts facts)
        {
            CellSpan inside = facts.Inside;
            int innerCells = (inside.ToX - inside.FromX + 1) * (inside.ToZ - inside.FromZ + 1);
            string pen = "a pen with inner cells " + AnimalRules.Cell(inside.FromX, inside.FromZ) + " to " + AnimalRules.Cell(inside.ToX, inside.ToZ) + " (" + innerCells + " cells)";
            string animals = "once the fence is closed, handlers rope the colony's roaming animals into it, and grazers eat its grass";
            IReadOnlyList<PenCell> toPlace = ToPlace(facts.Cells);
            if (toPlace.Count == 0 && facts.MarkerStands)
                return "the fence, gate and pen marker of " + pen + " already stand or are planned; " + animals;

            var placed = new List<string>();
            int fences = toPlace.Count(cell => cell.What == PenPiece.Fence);
            if (fences > 0)
                placed.Add(fences + (fences == 1 ? " fence" : " fences"));
            List<PenCell> gates = facts.Cells.Select(cell => cell.Cell).Where(cell => cell.What == PenPiece.Gate).ToList();
            if (toPlace.Any(cell => cell.What == PenPiece.Gate))
                placed.Add("a fence gate at " + string.Join(", ", gates.Select(gate => AnimalRules.Cell(gate.X, gate.Z))));
            if (!facts.MarkerStands)
                placed.Add("a pen marker at " + AnimalRules.Cell(facts.MarkerX, facts.MarkerZ));
            string needing = facts.Materials.Count == 0 ? "" : " needing " + string.Join(" and ", facts.Materials.Select(material => material.Needed + " " + material.Label));
            int standing = facts.Cells.Count(cell => cell.AlreadyStands);
            string kept = standing == 0 ? "" : "; " + standing + " cells of its fence already had a fence, wall or door, which stay";
            string next = facts.NobodyHasConstructionOn ? "nobody has Construction work on yet; set_work turns it on" : "colonists build it as Construction work";
            return "placed blueprints for " + string.Join(", ", placed) + " around " + pen + needing + kept + "; " + next + "; " + animals;
        }

        private static string CannotPlace(string what, int x, int z, string reason)
        {
            string trimmed = reason.Trim().TrimEnd('.');
            string place = "cannot place a " + what + " at " + AnimalRules.Cell(x, z);
            return trimmed.Length == 0 ? place : place + ": " + char.ToLowerInvariant(trimmed[0]) + trimmed.Substring(1);
        }
    }
}
