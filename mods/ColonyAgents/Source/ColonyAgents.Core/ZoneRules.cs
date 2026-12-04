using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record ZoneCells(int Usable, int OutsideMap, int NotSeen, int InAZone, int Blocked, int PoorSoil);

    public sealed record ZoneFacts(ZoneKind Kind, int FromX, int FromZ, int ToX, int ToZ, ZoneCells Cells, bool NobodyCanGrow, string PlantLabel);

    public sealed record ZoneCell(int X, int Z);

    public abstract record ShrinkPlan;

    public sealed record CellsToRemove(IReadOnlyList<ZoneCell> Cells, string Done) : ShrinkPlan;

    public sealed record ShrinkRefused(string Reason) : ShrinkPlan;

    public static class ZoneRules
    {
        public const int MostCells = 144;

        public static PlaceZone Sorted(PlaceZone order)
        {
            return new PlaceZone(order.Kind,
                Math.Min(order.FromX, order.ToX), Math.Min(order.FromZ, order.ToZ),
                Math.Max(order.FromX, order.ToX), Math.Max(order.FromZ, order.ToZ));
        }

        public static string? TooBig(PlaceZone order)
        {
            PlaceZone sorted = Sorted(order);
            decimal cells = ((decimal)sorted.ToX - sorted.FromX + 1) * ((decimal)sorted.ToZ - sorted.FromZ + 1);
            if (cells <= MostCells)
                return null;
            return "a zone can cover at most " + MostCells + " cells, and " + Span(sorted.FromX, sorted.FromZ, sorted.ToX, sorted.ToZ) + " is " + cells;
        }

        public static string? Refusal(ZoneFacts facts)
        {
            if (facts.Kind == ZoneKind.Growing && facts.NobodyCanGrow)
                return "nobody in the colony can do Growing work, so nobody would sow a growing zone";
            if (facts.Cells.Usable > 0)
                return null;
            return "none of the " + AllCells(facts.Cells) + " cells from " + Span(facts.FromX, facts.FromZ, facts.ToX, facts.ToZ)
                + " can be a " + Word(facts.Kind) + " zone (" + LeftOutReasons(facts.Cells) + ")";
        }

        public static string Made(ZoneFacts facts)
        {
            string made = "made a " + Word(facts.Kind) + " zone of " + facts.Cells.Usable + " cells from " + Span(facts.FromX, facts.FromZ, facts.ToX, facts.ToZ);
            string next = facts.Kind == ZoneKind.Growing
                ? " for " + facts.PlantLabel + "; colonists sow it as Growing work"
                : "; colonists haul items there";
            int leftOut = AllCells(facts.Cells) - facts.Cells.Usable;
            string leftOutText = leftOut == 0 ? "" : "; left out " + leftOut + " cells (" + LeftOutReasons(facts.Cells) + ")";
            return made + next + leftOutText;
        }

        public static ShrinkPlan Shrink(ShrinkZone order, IReadOnlyList<ZoneCell> zoneCells)
        {
            int fromX = Math.Min(order.FromX, order.ToX), toX = Math.Max(order.FromX, order.ToX);
            int fromZ = Math.Min(order.FromZ, order.ToZ), toZ = Math.Max(order.FromZ, order.ToZ);
            string rectangle = Span(fromX, fromZ, toX, toZ);
            List<ZoneCell> inside = zoneCells.Where(cell => cell.X >= fromX && cell.X <= toX && cell.Z >= fromZ && cell.Z <= toZ).ToList();
            if (inside.Count == 0)
            {
                string spans = zoneCells.Count == 0 ? "" : "; it spans " + Span(zoneCells.Min(cell => cell.X), zoneCells.Min(cell => cell.Z), zoneCells.Max(cell => cell.X), zoneCells.Max(cell => cell.Z));
                return new ShrinkRefused("none of the " + zoneCells.Count + " cells of " + order.Zone + " lie in " + rectangle + spans);
            }
            int left = zoneCells.Count - inside.Count;
            string after = left == 0 ? "; no cell is left, so the zone is gone" : "; " + left + " cells are left";
            return new CellsToRemove(inside, "removed " + inside.Count + " of the " + zoneCells.Count + " cells of " + order.Zone + " in " + rectangle + after);
        }

        public static string Deleted(string zone, int cellCount)
        {
            return "deleted " + zone + " and its " + cellCount + " cells; what lay on it stays where it is";
        }

        public static string Word(ZoneKind kind)
        {
            return kind == ZoneKind.Growing ? "growing" : "stockpile";
        }

        public static bool TryReadKind(string word, out ZoneKind kind)
        {
            switch (word.Trim().ToLowerInvariant())
            {
                case "stockpile": kind = ZoneKind.Stockpile; return true;
                case "growing": kind = ZoneKind.Growing; return true;
                default: kind = ZoneKind.Stockpile; return false;
            }
        }

        private static int AllCells(ZoneCells cells)
        {
            return cells.Usable + cells.OutsideMap + cells.NotSeen + cells.InAZone + cells.Blocked + cells.PoorSoil;
        }

        private static string LeftOutReasons(ZoneCells cells)
        {
            var reasons = new List<string>();
            if (cells.OutsideMap > 0) reasons.Add("outside the map: " + cells.OutsideMap);
            if (cells.NotSeen > 0) reasons.Add("not seen yet: " + cells.NotSeen);
            if (cells.InAZone > 0) reasons.Add("already in a zone: " + cells.InAZone);
            if (cells.Blocked > 0) reasons.Add("blocked by buildings, water or the map edge: " + cells.Blocked);
            if (cells.PoorSoil > 0) reasons.Add("soil too poor to grow in: " + cells.PoorSoil);
            return string.Join(", ", reasons);
        }

        private static string Span(int fromX, int fromZ, int toX, int toZ)
        {
            return "(" + fromX + "," + fromZ + ") to (" + toX + "," + toZ + ")";
        }
    }
}
