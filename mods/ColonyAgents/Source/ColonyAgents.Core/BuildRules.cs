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
        bool CannotConstruct,
        bool ConstructionOff,
        int SkillNeeded,
        int SkillLevel,
        IReadOnlyList<MaterialCount> Materials);

    public static class BuildRules
    {
        public const string KnownWords = "campfire, crafting_spot, sleeping_spot, butcher_spot, wall or door";

        public static string? Refusal(BuildFacts facts)
        {
            if (facts.CellRefusal != null)
            {
                string reason = facts.CellRefusal.Trim().TrimEnd('.');
                string place = "cannot place a " + facts.Label + " at " + Cell(facts.CellX, facts.CellZ);
                return reason.Length == 0 ? place : place + ": " + char.ToLowerInvariant(reason[0]) + reason.Substring(1);
            }
            if (!facts.NeedsBuilding)
                return null;
            if (facts.CannotConstruct)
                return "you are incapable of Construction work, so you cannot build a " + facts.Label;
            if (facts.SkillLevel < facts.SkillNeeded)
                return "your Construction skill is too low: a " + facts.Label + " needs " + facts.SkillNeeded + ", you have " + facts.SkillLevel;
            List<MaterialCount> missing = facts.Materials.Where(material => material.OnMap < material.Needed).ToList();
            if (missing.Count == 0)
                return null;
            return "a " + facts.Label + " needs " + string.Join(" and ", missing.Select(material => material.Needed + " " + material.Label))
                + " and the map has " + string.Join(" and ", missing.Select(material => material.OnMap + " " + material.Label)) + " you can use";
        }

        public static string Placed(BuildFacts facts)
        {
            string where = Cell(facts.CellX, facts.CellZ);
            if (!facts.NeedsBuilding)
                return "placed a " + facts.Label + " at " + where;
            string needing = facts.Materials.Count == 0 ? "" : " needing " + string.Join(" and ", facts.Materials.Select(material => material.Needed + " " + material.Label));
            string next = facts.ConstructionOff ? "your Construction work is off, so nobody builds it yet" : "colonists build it as Construction work";
            return "placed a blueprint for a " + facts.Label + " at " + where + needing + "; " + next;
        }

        public static string DefName(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Campfire: return "Campfire";
                case BuildingKind.CraftingSpot: return "CraftingSpot";
                case BuildingKind.SleepingSpot: return "SleepingSpot";
                case BuildingKind.ButcherSpot: return "ButcherSpot";
                case BuildingKind.Wall: return "Wall";
                default: return "Door";
            }
        }

        public static string Word(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Campfire: return "campfire";
                case BuildingKind.CraftingSpot: return "crafting_spot";
                case BuildingKind.SleepingSpot: return "sleeping_spot";
                case BuildingKind.ButcherSpot: return "butcher_spot";
                case BuildingKind.Wall: return "wall";
                default: return "door";
            }
        }

        public static bool TryReadKind(string word, out BuildingKind kind)
        {
            switch (word.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_'))
            {
                case "campfire": kind = BuildingKind.Campfire; return true;
                case "crafting_spot": kind = BuildingKind.CraftingSpot; return true;
                case "sleeping_spot": kind = BuildingKind.SleepingSpot; return true;
                case "butcher_spot": kind = BuildingKind.ButcherSpot; return true;
                case "wall": kind = BuildingKind.Wall; return true;
                case "door": kind = BuildingKind.Door; return true;
                default: kind = BuildingKind.Campfire; return false;
            }
        }

        private static string Cell(int x, int z)
        {
            return "(" + x + "," + z + ")";
        }
    }
}
