using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record StockReading(string Label, int Count);

    public sealed record CellBox(int MinX, int MinZ, int MaxX, int MaxZ)
    {
        public int CellsAwayFrom(int cellX, int cellZ)
        {
            int outsideX = Math.Max(Math.Max(MinX - cellX, 0), cellX - MaxX);
            int outsideZ = Math.Max(Math.Max(MinZ - cellZ, 0), cellZ - MaxZ);
            return ColonyText.CellsAway(0, 0, outsideX, outsideZ);
        }
    }

    public abstract record ZoneReading(string Label, int CellCount, CellBox Bounds);

    public sealed record StockpileZone(string Label, int CellCount, CellBox Bounds, int FreeCells) : ZoneReading(Label, CellCount, Bounds);

    public sealed record GrowingZone(string Label, int CellCount, CellBox Bounds, string Plant, int SownCells) : ZoneReading(Label, CellCount, Bounds);

    public sealed record OtherZone(string Label, int CellCount, CellBox Bounds) : ZoneReading(Label, CellCount, Bounds);

    public sealed record PlacedThing(string Label, int CellX, int CellZ);

    public enum BuildStage { Blueprint, Frame }

    public sealed record PlannedBuild(string Label, int CellX, int CellZ, BuildStage Stage);

    public abstract record BillRepeat;

    public sealed record RepeatForever : BillRepeat;

    public sealed record RepeatCount(int Left) : BillRepeat;

    public sealed record RepeatUntilHave(int Target, int Have) : BillRepeat;

    public sealed record BillReading(string Recipe, string Bench, int BenchX, int BenchZ, BillRepeat Repeat)
    {
        public bool Suspended { get; init; }
    }

    public sealed record ColonyView
    {
        public IReadOnlyList<StockReading> Stock { get; init; } = Array.Empty<StockReading>();
        public IReadOnlyList<ZoneReading> Zones { get; init; } = Array.Empty<ZoneReading>();
        public IReadOnlyList<PlacedThing> Buildings { get; init; } = Array.Empty<PlacedThing>();
        public IReadOnlyList<PlannedBuild> Planned { get; init; } = Array.Empty<PlannedBuild>();
        public IReadOnlyList<BillReading> Bills { get; init; } = Array.Empty<BillReading>();
        public SoilPatch? FertileSoil { get; init; }
    }

    public static class ColonyViewText
    {
        public const string Heading = "The colony, nearest to me first:";
        public const int MostStockKinds = 8;
        public const int MostZones = 3;
        public const int MostBuildingKinds = 6;
        public const int MostPlannedKinds = 3;
        public const int MostBills = 3;

        public static void Append(StringBuilder text, ColonistFacts facts)
        {
            if (!(facts.ColonyView is ColonyView view))
                return;
            text.AppendLine(Heading);
            text.AppendLine("  Stock: " + StockText(view.Stock));
            AppendGroup(text, "Zones", ColonyText.Capped(view.Zones
                .OrderBy(zone => zone.Bounds.CellsAwayFrom(facts.CellX, facts.CellZ))
                .ThenBy(zone => zone.Label, StringComparer.Ordinal)
                .Select(zone => ZoneLine(zone, facts.CellX, facts.CellZ)), MostZones));
            text.AppendLine("  Fertile soil: " + SoilText(view.FertileSoil));
            AppendGroup(text, "Buildings", KindLines(view.Buildings.Select(building => (ColonyText.Shorten(building.Label), building.CellX, building.CellZ)), facts, MostBuildingKinds));
            AppendGroup(text, "Blueprints and frames", KindLines(view.Planned.Select(planned => (ColonyText.Shorten(planned.Label) + " " + StageWord(planned.Stage), planned.CellX, planned.CellZ)), facts, MostPlannedKinds));
            AppendGroup(text, "Bills", ColonyText.Capped(view.Bills
                .OrderBy(bill => ColonyText.CellsAway(facts.CellX, facts.CellZ, bill.BenchX, bill.BenchZ))
                .Select(BillLine), MostBills));
        }

        private static string StockText(IReadOnlyList<StockReading> stock)
        {
            if (stock.Count == 0)
                return "none";
            return string.Join(", ", ColonyText.Capped(stock
                .OrderByDescending(kind => kind.Count)
                .ThenBy(kind => kind.Label, StringComparer.Ordinal)
                .Select(kind => ColonyText.Shorten(kind.Label) + " x" + kind.Count), MostStockKinds));
        }

        private static string SoilText(SoilPatch? patch)
        {
            if (patch == null)
                return "none free to farm within " + SoilFinder.MostCellsAway + " cells";
            return Cell(patch.FromX, patch.FromZ) + " to " + Cell(patch.ToX, patch.ToZ) + ", " + patch.UsableCells + " of " + SoilFinder.Side * SoilFinder.Side + " cells free to farm, "
                + (patch.CellsAway == 0 ? "around you" : ColonyText.AwayText(patch.CellsAway));
        }

        private static string ZoneLine(ZoneReading zone, int cellX, int cellZ)
        {
            string cells = (zone.CellCount == 1 ? "1 cell" : zone.CellCount + " cells") + " from " + Cell(zone.Bounds.MinX, zone.Bounds.MinZ) + " to " + Cell(zone.Bounds.MaxX, zone.Bounds.MaxZ);
            string described = zone switch
            {
                StockpileZone stockpile => "stockpile, " + cells + ", " + stockpile.FreeCells + " free",
                GrowingZone growing => "growing " + ColonyText.Shorten(growing.Plant) + ", " + cells + ", " + growing.SownCells + " sown",
                OtherZone _ => cells,
                _ => throw new ArgumentOutOfRangeException(nameof(zone), zone, "no text for this kind of zone"),
            };
            int distance = zone.Bounds.CellsAwayFrom(cellX, cellZ);
            return ColonyText.Shorten(zone.Label) + ": " + described + ", " + (distance == 0 ? "around you" : ColonyText.AwayText(distance));
        }

        private static IEnumerable<string> KindLines(IEnumerable<(string label, int cellX, int cellZ)> things, ColonistFacts facts, int mostKinds)
        {
            return ColonyText.Capped(things
                .Select(thing => (thing.label, thing.cellX, thing.cellZ, distance: ColonyText.CellsAway(facts.CellX, facts.CellZ, thing.cellX, thing.cellZ)))
                .GroupBy(thing => thing.label)
                .Select(kind => (count: kind.Count(), nearest: kind.OrderBy(thing => thing.distance).ThenBy(thing => thing.cellX).ThenBy(thing => thing.cellZ).First()))
                .OrderBy(kind => kind.nearest.distance)
                .ThenBy(kind => kind.nearest.label, StringComparer.Ordinal)
                .Select(kind => KindLine(kind.nearest.label, kind.count, Cell(kind.nearest.cellX, kind.nearest.cellZ) + ", " + ColonyText.AwayText(kind.nearest.distance))), mostKinds);
        }

        private static string KindLine(string label, int count, string where)
        {
            return count == 1 ? label + " at " + where : label + " x" + count + ", nearest at " + where;
        }

        private static string StageWord(BuildStage stage)
        {
            switch (stage)
            {
                case BuildStage.Blueprint: return "blueprint";
                case BuildStage.Frame: return "frame";
                default: throw new ArgumentOutOfRangeException(nameof(stage), stage, "no word for this build stage");
            }
        }

        private static string BillLine(BillReading bill)
        {
            string repeat = bill.Repeat switch
            {
                RepeatForever _ => "forever",
                RepeatCount count => count.Left + " left",
                RepeatUntilHave until => "have " + until.Have + " of " + until.Target,
                _ => throw new ArgumentOutOfRangeException(nameof(bill), bill.Repeat, "no text for this bill repeat"),
            };
            return ColonyText.Shorten(bill.Recipe) + " at " + ColonyText.Shorten(bill.Bench) + " " + Cell(bill.BenchX, bill.BenchZ) + ": " + repeat + (bill.Suspended ? ", suspended" : "");
        }

        private static void AppendGroup(StringBuilder text, string name, IEnumerable<string> lines)
        {
            List<string> shown = lines.ToList();
            if (shown.Count == 0)
            {
                text.AppendLine("  " + name + ": none");
                return;
            }
            text.AppendLine("  " + name + ":");
            foreach (string line in shown)
                text.AppendLine("    " + line);
        }

        private static string Cell(int cellX, int cellZ)
        {
            return "(" + cellX + "," + cellZ + ")";
        }
    }
}
