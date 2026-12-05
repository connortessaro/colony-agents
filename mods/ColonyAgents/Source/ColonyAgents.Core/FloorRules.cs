using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record BlockedCell(int X, int Z, string Reason);

    public sealed record FloorCells(int Usable, int AlreadyLaid, int OutsideMap, int Unexplored, int Blocked, BlockedCell? FirstBlocked)
    {
        public int All => Usable + AlreadyLaid + OutsideMap + Unexplored + Blocked;
    }

    public sealed record FloorFacts(
        string Label,
        CellSpan Area,
        bool WholeRoom,
        FloorCells Cells,
        bool NobodyCanConstruct,
        bool NobodyHasConstructionOn,
        int SkillNeeded,
        int BestSkillLevel,
        IReadOnlyList<MaterialCount> Materials);

    public static class FloorRules
    {
        public const int MostCells = 225;

        public static CellSpan Rectangle(int x, int z, int x2, int z2)
        {
            return new CellSpan(Math.Min(x, x2), Math.Min(z, z2), Math.Max(x, x2), Math.Max(z, z2));
        }

        public static string? TooBig(LayFloor order)
        {
            if (!(order.ToX is int x2 && order.ToZ is int z2))
                return null;
            CellSpan area = Rectangle(order.CellX, order.CellZ, x2, z2);
            decimal cells = ((decimal)area.ToX - area.FromX + 1) * ((decimal)area.ToZ - area.FromZ + 1);
            if (cells <= MostCells)
                return null;
            return "a floor order covers at most " + MostCells + " cells, and " + Span(area) + " is " + cells;
        }

        public static string NotInARoom(int x, int z)
        {
            return Cell(x, z) + " is not inside a closed room; give x2 and z2 to floor a rectangle, or close the room first";
        }

        public static string RoomTooBig(int x, int z, int cells)
        {
            return "the room at " + Cell(x, z) + " has " + cells + " cells, more than the " + MostCells + " one floor order covers; give x2 and z2 to floor part of it";
        }

        public static string? Refusal(FloorFacts facts)
        {
            if (facts.Cells.Usable == 0)
            {
                if (facts.Cells.AlreadyLaid > 0)
                    return null;
                return "none of the " + facts.Cells.All + " cells " + Where(facts) + " can take " + facts.Label + " (" + LeftOutReasons(facts) + ")";
            }
            if (facts.NobodyCanConstruct)
                return "nobody in the colony can do Construction work, so nobody can lay " + facts.Label;
            if (facts.BestSkillLevel < facts.SkillNeeded)
                return "nobody in the colony has the Construction skill for " + facts.Label + ": it needs " + facts.SkillNeeded + ", the best is " + facts.BestSkillLevel;
            List<MaterialCount> missing = facts.Materials.Where(material => material.OnMap < material.Needed).ToList();
            if (missing.Count == 0)
                return null;
            return facts.Label + " on " + facts.Cells.Usable + " cells needs " + string.Join(" and ", missing.Select(material => material.Needed + " " + material.Label))
                + " and the map has " + string.Join(" and ", missing.Select(material => material.OnMap + " " + material.Label)) + " the colony can use";
        }

        public static string Laid(FloorFacts facts)
        {
            int leftOut = facts.Cells.All - facts.Cells.Usable;
            string leftOutText = leftOut == 0 ? "" : "; left out " + leftOut + " cells (" + LeftOutReasons(facts) + ")";
            if (facts.Cells.Usable == 0)
                return "placed no floor: " + facts.Label + " already lies or is planned on the cells " + Where(facts) + leftOutText;
            string needing = facts.Materials.Count == 0 ? "" : " needing " + string.Join(" and ", facts.Materials.Select(material => material.Needed + " " + material.Label));
            string next = facts.NobodyHasConstructionOn ? "nobody has Construction work on yet; set_work turns it on" : "colonists lay it as Construction work";
            return "placed " + facts.Label + " blueprints on " + facts.Cells.Usable + " cells " + Where(facts) + needing + leftOutText + "; " + next;
        }

        private static string Where(FloorFacts facts)
        {
            return (facts.WholeRoom ? "inside the room spanning " : "from ") + Span(facts.Area);
        }

        private static string LeftOutReasons(FloorFacts facts)
        {
            FloorCells cells = facts.Cells;
            var reasons = new List<string>();
            if (cells.AlreadyLaid > 0) reasons.Add("already " + facts.Label + ": " + cells.AlreadyLaid);
            if (cells.OutsideMap > 0) reasons.Add("outside the map: " + cells.OutsideMap);
            if (cells.Unexplored > 0) reasons.Add("unexplored: " + cells.Unexplored);
            if (cells.Blocked > 0) reasons.Add("cannot take it: " + cells.Blocked + BlockedExample(cells.FirstBlocked));
            return string.Join(", ", reasons);
        }

        private static string BlockedExample(BlockedCell? cell)
        {
            if (cell == null)
                return "";
            string reason = cell.Reason.Trim().TrimEnd('.');
            return reason.Length == 0 ? ", such as " + Cell(cell.X, cell.Z) : ", such as " + Cell(cell.X, cell.Z) + ": " + char.ToLowerInvariant(reason[0]) + reason.Substring(1);
        }

        private static string Span(CellSpan area)
        {
            return Cell(area.FromX, area.FromZ) + " to " + Cell(area.ToX, area.ToZ);
        }

        private static string Cell(int x, int z)
        {
            return "(" + x + "," + z + ")";
        }
    }
}
