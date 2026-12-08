using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record SavedOrderTarget(string Kind, string Id, IReadOnlyList<string>? Blueprints)
    {
        public static SavedOrderTarget? From(OrderTarget target)
        {
            return target switch
            {
                BlueprintsTarget blueprints => new SavedOrderTarget("blueprints", "", blueprints.Placed.Select(WriteBlueprint).ToList()),
                BillTarget bill => new SavedOrderTarget("bill", bill.BillId, null),
                StockpileTarget stockpile => new SavedOrderTarget("stockpile", stockpile.ZoneId.ToString(), null),
                ResearchTarget research => new SavedOrderTarget("research", research.ProjectDefName, null),
                _ => null,
            };
        }

        public OrderTarget? ToTarget()
        {
            return Kind switch
            {
                "blueprints" => new BlueprintsTarget((Blueprints ?? new List<string>()).Select(ReadBlueprint).OfType<PlacedBlueprint>().ToList()),
                "bill" => new BillTarget(Id),
                "stockpile" => int.TryParse(Id, out int zoneId) ? new StockpileTarget(zoneId) : null,
                "research" => new ResearchTarget(Id),
                _ => null,
            };
        }

        private static string WriteBlueprint(PlacedBlueprint placed)
        {
            return placed.DefName + "|" + (placed.IsFloor ? "floor" : "thing") + "|" + placed.X + "|" + placed.Z;
        }

        private static PlacedBlueprint? ReadBlueprint(string saved)
        {
            string[] parts = (saved ?? "").Split('|');
            if (parts.Length != 4 || !int.TryParse(parts[2], out int x) || !int.TryParse(parts[3], out int z))
                return null;
            return new PlacedBlueprint(parts[0], parts[1] == "floor", x, z);
        }
    }
}
