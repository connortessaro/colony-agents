using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Researching
    {
        public static ResearchFacts Read(Map map)
        {
            return new ResearchFacts(
                VisibleProjects().Select(Project).ToList(),
                map.listerBuildings.allBuildingsColonist.Any(building => building is Building_ResearchBench),
                map.mapPawns.FreeColonistsSpawned.Where(DoesResearch).Select(pawn => pawn.Name.ToStringShort).ToList());
        }

        public static ActionResult Start(Pawn pawn, StartResearch order)
        {
            Map? map = pawn.MapHeld;
            if (map == null)
                return new Refused("you are not on a map");
            ResearchFacts facts = Read(map);
            ResearchPick pick = ResearchRules.Pick(order.Project, facts.Projects);
            if (pick is ResearchRefused refused)
                return new Refused(refused.Reason);
            ResearchProject found = ((ResearchFound)pick).Project;
            Find.ResearchManager.SetCurrentProject(VisibleProjects().First(project => project.label == found.Label));
            return new Done(ResearchRules.Started(found, facts));
        }

        private static IEnumerable<ResearchProjectDef> VisibleProjects()
        {
            return DefDatabase<ResearchProjectDef>.AllDefsListForReading
                .Where(def => def.baseCost > 0f && def.knowledgeCategory == null && !def.label.NullOrEmpty() && !def.IsHidden)
                .Where(def => Find.Storyteller.difficulty.AllowedBy(def.hideWhen) || Find.ResearchManager.IsCurrentProject(def));
        }

        private static ResearchProject Project(ResearchProjectDef def)
        {
            return new ResearchProject(def.label, (int)def.CostApparent)
            {
                PercentDone = (int)(def.ProgressPercent * 100f),
                Finished = def.IsFinished,
                IsCurrent = Find.ResearchManager.IsCurrentProject(def),
                MissingPrerequisites = (def.prerequisites ?? new List<ResearchProjectDef>())
                    .Concat(def.hiddenPrerequisites ?? new List<ResearchProjectDef>())
                    .Where(prerequisite => !prerequisite.IsFinished)
                    .Select(prerequisite => prerequisite.label)
                    .Distinct()
                    .ToList(),
                MissingBench = MissingBench(def),
                OtherLocks = OtherLocks(def),
                UnlocksBuildings = def.UnlockedDefs.OfType<ThingDef>()
                    .Where(thing => thing.BuildableByPlayer && !thing.label.NullOrEmpty())
                    .Select(thing => thing.label)
                    .Distinct()
                    .ToList(),
            };
        }

        private static List<string> MissingBench(ResearchProjectDef def)
        {
            bool needsSpecialBench = def.requiredResearchBuilding != null || !def.requiredResearchFacilities.NullOrEmpty();
            if (!needsSpecialBench || def.PlayerHasAnyAppropriateResearchBench)
                return new List<string>();
            var needed = new List<string>();
            if (def.requiredResearchBuilding != null)
                needed.Add(def.requiredResearchBuilding.label);
            needed.AddRange((def.requiredResearchFacilities ?? new List<ThingDef>()).Select(facility => facility.label));
            return needed;
        }

        private static List<string> OtherLocks(ResearchProjectDef def)
        {
            var locks = new List<string>();
            if (!def.TechprintRequirementMet)
                locks.Add("InsufficientTechprintsApplied".Translate(def.TechprintsApplied, def.TechprintCount).Resolve());
            if (!def.PlayerMechanitorRequirementMet)
                locks.Add("MissingRequiredMechanitor".Translate().Resolve());
            if (!def.InspectionRequirementsMet)
                locks.Add("MissingGravEngineInspection".Translate().Resolve());
            if (!def.AnalyzedThingsRequirementsMet)
                locks.AddRange(def.requiredAnalyzed.Select(thing => "NotStudied".Translate(thing.LabelCap).Resolve()));
            return locks;
        }

        private static bool DoesResearch(Pawn pawn)
        {
            return pawn.workSettings != null
                && pawn.workSettings.EverWork
                && !pawn.WorkTypeIsDisabled(WorkTypeDefOf.Research)
                && pawn.workSettings.GetPriority(WorkTypeDefOf.Research) > 0;
        }
    }
}
