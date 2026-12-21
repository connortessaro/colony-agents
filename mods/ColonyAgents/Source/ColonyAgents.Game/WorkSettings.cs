using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class WorkSettings
    {
        public static ActionResult SetPriority(Pawn pawn, string askedWorkType, int priority)
        {
            if (pawn.workSettings == null || !pawn.workSettings.EverWork)
                return new Refused("you do no work at all");
            List<WorkTypeDef> workTypes = WorkTypesInOrder();
            WorkTypeDef? workType = workTypes.FirstOrDefault(def => NamesOf(def).Any(name => NameMatching.Same(askedWorkType, name)));
            if (workType == null)
                return new Refused(WorkRules.UnknownWorkType(askedWorkType, workTypes.Select(def => def.defName).ToList()));
            var facts = new WorkFacts(
                WorkType: workType.defName,
                Priority: priority,
                PriorityBefore: pawn.workSettings.GetPriority(workType),
                CannotDo: pawn.WorkTypeIsDisabled(workType));
            string? refusal = WorkRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);
            pawn.workSettings.SetPriority(workType, priority);
            return new Done(WorkRules.Done(facts));
        }

        public static bool DoesWork(Pawn pawn, WorkTypeDef workType)
        {
            return pawn.workSettings != null
                && pawn.workSettings.EverWork
                && !pawn.WorkTypeIsDisabled(workType)
                && pawn.workSettings.GetPriority(workType) > 0;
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

        private static void TurnOnManualPriorities()
        {
            if (Current.Game.playSettings.useWorkPriorities)
                return;
            Current.Game.playSettings.useWorkPriorities = true;
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
            {
                if (pawn.Faction == Faction.OfPlayer && pawn.workSettings != null)
                    pawn.workSettings.Notify_UseWorkPrioritiesChanged();
            }
        }

        public static void TurnOnManualPrioritiesAndSelfTend(IReadOnlyList<Pawn> colonists)
        {
            TurnOnManualPriorities();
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
                bool rescuesTheDowned = workType == WorkTypeDefOf.Doctor;
                int after = PrioritySeed.Seeded(StrongestPassion(pawn, workType), pawn.WorkTypeIsDisabled(workType), before, rescuesTheDowned);
                if (after == before)
                    continue;
                pawn.workSettings.SetPriority(workType, after);
                seeded.Add(workType.defName + " " + after);
            }
            if (seeded.Count > 0)
                Log.Message("[ColonyAgents] set work priorities from passions for " + pawn.Name.ToStringShort + ": " + string.Join(", ", seeded));
        }

        public static void AnswerHostilesByFightingIfAble(Pawn pawn)
        {
            if (pawn.playerSettings == null)
                return;
            bool canDoViolence = !pawn.WorkTagIsDisabled(WorkTags.Violent);
            HostilityAnswer answer = HostilityRules.AnswerFor(canDoViolence);
            pawn.playerSettings.hostilityResponse = answer == HostilityAnswer.Attack ? HostilityResponseMode.Attack : HostilityResponseMode.Flee;
            Log.Message("[ColonyAgents] " + pawn.Name.ToStringShort + " answers hostiles by " + (answer == HostilityAnswer.Attack ? "attacking" : "fleeing, being unable to fight"));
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
