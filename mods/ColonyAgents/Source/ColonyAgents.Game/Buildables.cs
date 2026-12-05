using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Buildables
    {
        public static List<ThingDef> AllDefs()
        {
            return DefDatabase<ThingDef>.AllDefs
                .Where(def => def.BuildableByPlayer && def.canGenerateDefaultDesignator && !def.label.NullOrEmpty())
                .OrderByDescending(def => def.designationCategory.order)
                .ThenBy(def => def.uiOrder)
                .ThenBy(def => def.label)
                .ToList();
        }

        public static List<TerrainDef> AllFloorDefs()
        {
            return DefDatabase<TerrainDef>.AllDefs
                .Where(def => def.BuildableByPlayer && def.canGenerateDefaultDesignator && !def.label.NullOrEmpty())
                .OrderBy(def => def.uiOrder)
                .ThenBy(def => def.label)
                .ToList();
        }

        public static BuildLock? Lock(BuildableDef def, Map map)
        {
            List<string> missingResearch = (def.researchPrerequisites ?? new List<ResearchProjectDef>())
                .Concat(def.designationCategory.researchPrerequisites ?? new List<ResearchProjectDef>())
                .Where(project => !project.IsFinished)
                .Select(project => project.label)
                .Distinct()
                .ToList();
            List<string> missingBuildings = (def.buildingPrerequisites ?? new List<ThingDef>())
                .Where(building => !map.listerBuildings.ColonistsHaveBuilding(building))
                .Select(building => building.label)
                .ToList();
            if (missingResearch.Count == 0 && missingBuildings.Count == 0 && OtherwiseAllowed(def))
                return null;
            return new BuildLock(missingResearch, missingBuildings);
        }

        public static IReadOnlyList<Buildable> CanBuildNow(Map map)
        {
            var counts = new Dictionary<ThingDef, int>();
            return AllDefs().Cast<BuildableDef>().Concat(AllFloorDefs()).Where(def => Lock(def, map) == null).Select(def => Read(def, map, counts)).ToList();
        }

        public static IReadOnlyList<MaterialAmount> StuffOnMap(Map map)
        {
            return DefDatabase<ThingDef>.AllDefs
                .Where(def => def.IsStuff)
                .Select(def => new MaterialAmount(def.label, CountOnMap(map, def)))
                .Where(material => material.Count > 0)
                .ToList();
        }

        public static Buildable Read(BuildableDef def, Map map, Dictionary<ThingDef, int> counts)
        {
            List<MaterialAmount> fixedCost = (def.CostList ?? new List<ThingDefCountClass>())
                .Select(cost => new MaterialAmount(cost.thingDef.label, cost.count))
                .ToList();
            if (!def.MadeFromStuff)
            {
                var only = new MaterialChoice("", true, Materials(def, null, map, counts));
                return new Buildable(def.label, def.designationCategory.label, 0, fixedCost, "", new[] { only });
            }
            List<MaterialChoice> choices = GenStuff.AllowedStuffsFor(def)
                .Select(stuff => new MaterialChoice(stuff.label, stuff.stuffProps.canSuggestUseDefaultStuff, Materials(def, stuff, map, counts)))
                .ToList();
            return new Buildable(def.label, def.designationCategory.label, def.CostStuffCount, fixedCost, GenStuff.DefaultStuffFor(def)?.label ?? "", choices);
        }

        public static ThingDef? StuffCalled(ThingDef def, string label)
        {
            return GenStuff.AllowedStuffsFor(def).FirstOrDefault(stuff => stuff.label == label);
        }

        private static bool OtherwiseAllowed(BuildableDef def)
        {
            TechLevel playerTech = Faction.OfPlayer.def.techLevel;
            if (def.minTechLevelToBuild != TechLevel.Undefined && playerTech < def.minTechLevelToBuild)
                return false;
            if (def.maxTechLevelToBuild != TechLevel.Undefined && playerTech > def.maxTechLevelToBuild)
                return false;
            if (!Find.Storyteller.difficulty.AllowedToBuild(def))
                return false;
            if (def.PlaceWorkers != null && def.PlaceWorkers.Any(worker => !worker.IsBuildDesignatorVisible(def)))
                return false;
            return def.discoveryPrerequisites == null || !def.discoveryPrerequisites.Any(Find.HiddenItemsManager.Hidden);
        }

        private static List<MaterialCount> Materials(BuildableDef def, ThingDef? stuff, Map map, Dictionary<ThingDef, int> counts)
        {
            return def.CostListAdjusted(stuff, errorOnNullStuff: false)
                .Select(cost => new MaterialCount(cost.thingDef.label, cost.count, CachedCount(map, cost.thingDef, counts)))
                .ToList();
        }

        private static int CachedCount(Map map, ThingDef material, Dictionary<ThingDef, int> counts)
        {
            if (!counts.TryGetValue(material, out int count))
            {
                count = CountOnMap(map, material);
                counts[material] = count;
            }
            return count;
        }

        public static int CountOnMap(Map map, ThingDef material)
        {
            return map.listerThings.ThingsOfDef(material).Sum(thing => thing.stackCount);
        }
    }
}
