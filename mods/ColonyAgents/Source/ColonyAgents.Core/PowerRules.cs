using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record PowerTarget(string Label, int X, int Z)
    {
        public string Named => Label.Length == 0 ? "(" + X + "," + Z + ")" : "the " + Label + " at (" + X + "," + Z + ")";
    }

    public sealed record ConnectFacts(
        PowerTarget Target,
        string ConduitLabel,
        IReadOnlyList<(int X, int Z)> NewConduits,
        bool NobodyCanConstruct,
        bool NobodyHasConstructionOn,
        IReadOnlyList<MaterialCount> Materials);

    public static class PowerRules
    {
        public static string NothingToConnectFrom(PowerTarget target)
        {
            return "nothing to connect " + target.Named + " to: no other generator is built or planned; build a generator first";
        }

        public static string AlreadyPowered(PowerTarget target)
        {
            return target.Named + " is already on a net with a generator";
        }

        public static string NoPath(PowerTarget target)
        {
            return "no path for conduit from a power net to " + target.Named + ": walls, water or buildings block every way";
        }

        public static string TooLong(PowerTarget target)
        {
            return "no path of at most " + ConduitRoutes.MostConduits + " conduits reaches " + target.Named + " from a power net; build a generator closer to it";
        }

        public static string? Refusal(ConnectFacts facts)
        {
            if (facts.NewConduits.Count == 0)
                return null;
            if (facts.NobodyCanConstruct)
                return "nobody in the colony can do Construction work, so nobody can build " + facts.ConduitLabel;
            List<MaterialCount> missing = facts.Materials.Where(material => material.OnMap < material.Needed).ToList();
            if (missing.Count == 0)
                return null;
            return facts.NewConduits.Count + " " + facts.ConduitLabel + " need " + string.Join(" and ", missing.Select(material => material.Needed + " " + material.Label))
                + " and the map has " + string.Join(" and ", missing.Select(material => material.OnMap + " " + material.Label)) + " the colony can use";
        }

        public static string Placed(ConnectFacts facts)
        {
            if (facts.NewConduits.Count == 0)
                return "placed 0 " + facts.ConduitLabel + ": a power line already comes within " + ConduitRoutes.ReachCells + " cells of " + facts.Target.Named + ", and a building connects to it when built";
            (int X, int Z) first = facts.NewConduits[0];
            (int X, int Z) last = facts.NewConduits[^1];
            string needing = facts.Materials.Count == 0 ? "" : " needing " + string.Join(" and ", facts.Materials.Select(material => material.Needed + " " + material.Label));
            string next = facts.NobodyHasConstructionOn ? "nobody has Construction work on yet; set_work turns it on" : "colonists build them as Construction work";
            return "placed " + facts.NewConduits.Count + " " + facts.ConduitLabel + " blueprints from (" + first.X + "," + first.Z + ") to (" + last.X + "," + last.Z + ")"
                + " to bring power to " + facts.Target.Named + needing + "; " + next;
        }
    }
}
