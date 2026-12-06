using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record MaterialCount(string Label, int Needed, int OnMap);

    public sealed record BuildFacts(
        string Label,
        int CellX,
        int CellZ,
        string? CellRefusal,
        bool NeedsBuilding,
        bool NobodyCanConstruct,
        bool NobodyHasConstructionOn,
        int SkillNeeded,
        int BestSkillLevel,
        IReadOnlyList<MaterialCount> Materials)
    {
        public Facing? Facing { get; init; }
        public CellSpan? Covers { get; init; }
        public BlockedDoor? BlocksDoor { get; init; }
    }

    public sealed record CellSpan(int FromX, int FromZ, int ToX, int ToZ);

    public static class BuildRules
    {
        public static string? Refusal(BuildFacts facts)
        {
            if (facts.CellRefusal != null)
            {
                string reason = facts.CellRefusal.Trim().TrimEnd('.');
                string place = "cannot place " + WithArticle(facts.Label) + " at " + Cell(facts.CellX, facts.CellZ);
                return reason.Length == 0 ? place : place + ": " + char.ToLowerInvariant(reason[0]) + reason.Substring(1);
            }
            if (facts.BlocksDoor != null)
                return DoorRules.Refusal(facts.BlocksDoor);
            if (!facts.NeedsBuilding)
                return null;
            if (facts.NobodyCanConstruct)
                return "nobody in the colony can do Construction work, so nobody can build " + WithArticle(facts.Label);
            if (facts.BestSkillLevel < facts.SkillNeeded)
                return "nobody in the colony has the Construction skill for " + WithArticle(facts.Label) + ": it needs " + facts.SkillNeeded + ", the best is " + facts.BestSkillLevel;
            List<MaterialCount> missing = facts.Materials.Where(material => material.OnMap < material.Needed).ToList();
            if (missing.Count == 0)
                return null;
            return WithArticle(facts.Label) + " needs " + string.Join(" and ", missing.Select(material => material.Needed + " " + material.Label))
                + " and the map has " + string.Join(" and ", missing.Select(material => material.OnMap + " " + material.Label)) + " the colony can use";
        }

        public static string Placed(BuildFacts facts)
        {
            string where = Cell(facts.CellX, facts.CellZ);
            if (facts.Facing is Facing facing)
                where += " facing " + BuildTool.Word(facing);
            if (facts.Covers is CellSpan covers)
                where += ", covering " + Cell(covers.FromX, covers.FromZ) + " to " + Cell(covers.ToX, covers.ToZ);
            if (!facts.NeedsBuilding)
                return "placed " + WithArticle(facts.Label) + " at " + where;
            string needing = facts.Materials.Count == 0 ? "" : " needing " + string.Join(" and ", facts.Materials.Select(material => material.Needed + " " + material.Label));
            string next = facts.NobodyHasConstructionOn ? "nobody has Construction work on yet; set_work turns it on" : "colonists build it as Construction work";
            return "placed a blueprint for " + WithArticle(facts.Label) + " at " + where + needing + "; " + next;
        }

        public static string WithArticle(string label)
        {
            bool vowel = label.Length > 0 && "aeiouAEIOU".IndexOf(label[0]) >= 0;
            return (vowel ? "an " : "a ") + label;
        }

        private static string Cell(int x, int z)
        {
            return "(" + x + "," + z + ")";
        }
    }
}
