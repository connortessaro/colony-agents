using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public enum HeatSource { Heater, Campfire }

    public sealed record HeatFacts(int CellX, int CellZ, bool OpenToTheOutside, bool ElectricityResearched, bool PoweredConduitNear, int HeaterSkillNeeded, int BestConstructionSkill, int CampfireWoodPerDay, IReadOnlyList<MaterialCount> HeaterMaterialsShort);

    public static class HeatRules
    {
        public const int PowerReachCells = 6;

        public static string? Refusal(HeatFacts facts)
        {
            if (facts.OpenToTheOutside)
                return Cell(facts) + " is outdoors or in a room open to the sky, so heat there escapes; place a heater inside a room with walls and a roof";
            return null;
        }

        public static HeatSource Source(HeatFacts facts)
        {
            return WhyNoHeater(facts) == null ? HeatSource.Heater : HeatSource.Campfire;
        }

        public static string Note(HeatFacts facts)
        {
            string? whyNoHeater = WhyNoHeater(facts);
            if (whyNoHeater == null)
                return "the heater draws power from the conduit nearby";
            return "a campfire, because " + whyNoHeater + "; it burns " + facts.CampfireWoodPerDay + " wood a day";
        }

        private static string? WhyNoHeater(HeatFacts facts)
        {
            if (!facts.ElectricityResearched)
                return "the colony has not researched electricity";
            if (!facts.PoweredConduitNear)
                return "no powered conduit runs within " + PowerReachCells + " cells of " + Cell(facts);
            if (facts.BestConstructionSkill < facts.HeaterSkillNeeded)
                return "an electric heater needs Construction skill " + facts.HeaterSkillNeeded + " and the best builder has " + facts.BestConstructionSkill;
            if (facts.HeaterMaterialsShort.Count > 0)
                return BuildRules.NeedsMaterials("an electric heater", facts.HeaterMaterialsShort);
            return null;
        }

        private static string Cell(HeatFacts facts)
        {
            return "(" + facts.CellX + "," + facts.CellZ + ")";
        }
    }
}
