using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum ZoneKind { Stockpile, Growing }

    public sealed record ZoneCells(int Usable, int OutsideMap, int NotSeen, int InAZone, int Blocked, int PoorSoil)
    {
        public int All => Usable + OutsideMap + NotSeen + InAZone + Blocked + PoorSoil;
    }

    public sealed record ZoneFacts(PlaceZone Order, ZoneCells Cells, bool NobodyCanGrow);

    public static class ZoneRules
    {
        public const int MostCells = 144;
        public const string KindsToPlace = "stockpile or growing";

        public static decimal CellsIn(PlaceZone order)
        {
            return ((decimal)order.ToX - order.FromX + 1) * ((decimal)order.ToZ - order.FromZ + 1);
        }

        public static string? TooBig(PlaceZone order)
        {
            decimal cells = CellsIn(order);
            if (cells <= MostCells)
                return null;
            return "a zone can cover at most " + MostCells + " cells, and " + Span(order) + " is " + cells + " cells";
        }

        public static string? Refusal(ZoneFacts facts)
        {
            if (facts.Order.Kind == ZoneKind.Growing && facts.NobodyCanGrow)
                return "nobody in the colony can do Growing work, so nobody would sow a growing zone";
            if (facts.Cells.Usable > 0)
                return null;
            return "none of the " + facts.Cells.All + " cells from " + Span(facts.Order) + " can be in a " + Word(facts.Order.Kind) + " zone (" + LeftOutReasons(facts.Cells, disconnected: 0) + ")";
        }

        public static string Made(ZoneFacts facts, string zoneLabel, int cellsInZone, string plantLabel)
        {
            string made = "made " + zoneLabel + ", a " + Word(facts.Order.Kind) + " zone of " + cellsInZone + " cells in " + Span(facts.Order);
            string use = facts.Order.Kind switch
            {
                ZoneKind.Growing => " for " + plantLabel + "; colonists with Growing work sow it",
                ZoneKind.Stockpile => "; colonists haul items there",
                _ => throw new ArgumentOutOfRangeException(nameof(facts), facts.Order.Kind, "no text for this zone kind"),
            };
            int leftOut = facts.Cells.All - cellsInZone;
            return made + use + (leftOut == 0 ? "" : "; left out " + leftOut + " cells (" + LeftOutReasons(facts.Cells, facts.Cells.Usable - cellsInZone) + ")");
        }

        public static IReadOnlyList<MapCell> LargestPiece(IReadOnlyList<MapCell> cells)
        {
            var unvisited = new HashSet<MapCell>(cells);
            var largest = new HashSet<MapCell>();
            foreach (MapCell start in cells)
            {
                if (!unvisited.Remove(start))
                    continue;
                var piece = new HashSet<MapCell> { start };
                var frontier = new Queue<MapCell>(piece);
                while (frontier.Count > 0)
                {
                    foreach (MapCell next in SideNeighbours(frontier.Dequeue()))
                    {
                        if (!unvisited.Remove(next))
                            continue;
                        piece.Add(next);
                        frontier.Enqueue(next);
                    }
                }
                if (piece.Count > largest.Count)
                    largest = piece;
            }
            return cells.Where(largest.Contains).ToList();
        }

        private static IEnumerable<MapCell> SideNeighbours(MapCell cell)
        {
            yield return cell with { X = cell.X + 1 };
            yield return cell with { X = cell.X - 1 };
            yield return cell with { Z = cell.Z + 1 };
            yield return cell with { Z = cell.Z - 1 };
        }

        public static string Word(ZoneKind kind)
        {
            switch (kind)
            {
                case ZoneKind.Stockpile: return "stockpile";
                case ZoneKind.Growing: return "growing";
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "no word for this zone kind");
            }
        }

        public static bool TryReadKind(string word, out ZoneKind kind)
        {
            switch (word.Trim().ToLowerInvariant())
            {
                case "stockpile":
                    kind = ZoneKind.Stockpile;
                    return true;
                case "growing":
                    kind = ZoneKind.Growing;
                    return true;
                default:
                    kind = ZoneKind.Stockpile;
                    return false;
            }
        }

        private static string LeftOutReasons(ZoneCells cells, int disconnected)
        {
            var reasons = new List<string>();
            if (cells.OutsideMap > 0) reasons.Add("outside the map: " + cells.OutsideMap);
            if (cells.NotSeen > 0) reasons.Add("not seen yet: " + cells.NotSeen);
            if (cells.InAZone > 0) reasons.Add("already in a zone: " + cells.InAZone);
            if (cells.Blocked > 0) reasons.Add("blocked by a building, water or the map edge: " + cells.Blocked);
            if (cells.PoorSoil > 0) reasons.Add("soil too poor to grow in: " + cells.PoorSoil);
            if (disconnected > 0) reasons.Add("cut off from the rest of the zone: " + disconnected);
            return string.Join(", ", reasons);
        }

        private static string Span(PlaceZone order)
        {
            return "(" + order.FromX + "," + order.FromZ + ") to (" + order.ToX + "," + order.ToZ + ")";
        }
    }
}
