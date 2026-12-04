using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class WorkSettings
    {
        public static ActionResult SetPriority(Pawn pawn, SetWorkPriority order)
        {
            if (Hands.CannotActNow(pawn) is JobRefused cannotAct)
                return new Refused(cannotAct.Reason);
            if (pawn.workSettings == null || !pawn.workSettings.EverWork)
                return new Refused("you have no work settings");
            List<WorkTypeDef> workTypes = WorkTypesInOrder();
            WorkTypeDef? workType = workTypes.FirstOrDefault(def => NamesOf(def).Any(name => NameMatching.Same(order.WorkType, name)));
            if (workType == null)
                return new Refused(WorkRules.UnknownWorkType(order.WorkType, workTypes.Select(def => def.defName).ToList()));

            var facts = new WorkFacts(
                WorkType: workType.defName,
                Priority: order.Priority,
                PriorityBefore: pawn.workSettings.GetPriority(workType),
                CannotDo: pawn.WorkTypeIsDisabled(workType),
                ManualPriorities: Find.PlaySettings.useWorkPriorities);
            string? refusal = WorkRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);
            pawn.workSettings.SetPriority(workType, order.Priority);
            return new Done(WorkRules.Done(facts));
        }

        public static IReadOnlyList<WorkPriorityReading> Priorities(Pawn pawn)
        {
            if (pawn.workSettings == null || !pawn.workSettings.EverWork)
                return new WorkPriorityReading[0];
            return WorkTypesInOrder()
                .Select(def => pawn.WorkTypeIsDisabled(def)
                    ? new WorkPriorityReading(def.defName, 0, true)
                    : new WorkPriorityReading(def.defName, pawn.workSettings.GetPriority(def), false))
                .ToList();
        }

        public static void TurnOnManualPrioritiesAndSelfTend(IReadOnlyList<Pawn> colonists)
        {
            if (!Current.Game.playSettings.useWorkPriorities)
            {
                Current.Game.playSettings.useWorkPriorities = true;
                foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
                {
                    if (pawn.Faction == Faction.OfPlayer && pawn.workSettings != null)
                        pawn.workSettings.Notify_UseWorkPrioritiesChanged();
                }
            }
            foreach (Pawn colonist in colonists)
            {
                if (colonist.playerSettings != null && !colonist.WorkTypeIsDisabled(WorkTypeDefOf.Doctor))
                    colonist.playerSettings.selfTend = true;
            }
            Log.Message("[ColonyAgents] turned on manual work priorities and self-tend for " + string.Join(", ", colonists.Select(colonist => colonist.Name.ToStringShort)));
        }

        public static void SeedFromPassions(Pawn pawn)
        {
            if (pawn.workSettings == null || !pawn.workSettings.EverWork || pawn.skills == null)
                return;
            var seeded = new List<string>();
            foreach (WorkTypeDef workType in WorkTypesInOrder())
            {
                int before = pawn.workSettings.GetPriority(workType);
                int after = PrioritySeed.Seeded(StrongestPassion(pawn, workType), pawn.WorkTypeIsDisabled(workType), before);
                if (after == before)
                    continue;
                pawn.workSettings.SetPriority(workType, after);
                seeded.Add(workType.defName + " " + after);
            }
            if (seeded.Count > 0)
                Log.Message("[ColonyAgents] set work priorities from passions for " + pawn.Name.ToStringShort + ": " + string.Join(", ", seeded));
        }

        public static void CoverFoodWork(IReadOnlyList<Pawn> colonists)
        {
            var priorities = colonists.Select(Priorities).ToList();
            foreach (string workTypeName in WorkCoverage.FoodWorkToCover(WorkCoverage.NobodyHasOn(priorities)))
            {
                WorkTypeDef? workType = DefDatabase<WorkTypeDef>.GetNamedSilentFail(workTypeName);
                if (workType == null)
                    continue;
                SkilledColonist? best = WorkCoverage.BestSkilled(colonists
                    .Where(colonist => colonist.workSettings != null && colonist.workSettings.EverWork && !colonist.WorkTypeIsDisabled(workType))
                    .Select(colonist => new SkilledColonist(colonist.thingIDNumber, BestSkillLevel(colonist, workType))));
                Pawn? chosen = best == null ? null : colonists.First(colonist => colonist.thingIDNumber == best.Id);
                if (chosen == null)
                    continue;
                chosen.workSettings.SetPriority(workType, WorkCoverage.PriorityForCoveredWork);
                Log.Message("[ColonyAgents] nobody had " + workTypeName + " on, so " + chosen.Name.ToStringShort + " has it at " + WorkCoverage.PriorityForCoveredWork);
            }
        }

        private static int BestSkillLevel(Pawn pawn, WorkTypeDef workType)
        {
            return workType.relevantSkills.Select(skill => pawn.skills.GetSkill(skill).Level).DefaultIfEmpty(0).Max();
        }

        private static PassionLevel StrongestPassion(Pawn pawn, WorkTypeDef workType)
        {
            return PrioritySeed.Strongest(workType.relevantSkills.Select(skill => Level(pawn.skills.GetSkill(skill).passion)));
        }

        private static PassionLevel Level(Passion passion)
        {
            switch (passion)
            {
                case Passion.Major: return PassionLevel.Major;
                case Passion.Minor: return PassionLevel.Minor;
                default: return PassionLevel.None;
            }
        }

        private static List<WorkTypeDef> WorkTypesInOrder()
        {
            return DefDatabase<WorkTypeDef>.AllDefsListForReading
                .Where(def => def.VisibleCurrently)
                .OrderByDescending(def => def.naturalPriority)
                .ToList();
        }

        private static IEnumerable<string> NamesOf(WorkTypeDef def)
        {
            return new[] { def.defName, def.labelShort, def.gerundLabel, def.pawnLabel }.Where(name => !name.NullOrEmpty());
        }
    }
}
