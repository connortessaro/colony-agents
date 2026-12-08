using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record WorkFacts(string Colonist, string WorkType, int Priority, int PriorityBefore, bool CannotDo, bool ManualPriorities);

    public static class WorkRules
    {
        public const int LowestPriority = 4;

        public static bool IsPriority(int priority)
        {
            return priority >= 0 && priority <= LowestPriority;
        }

        public static string UnknownWorkType(string asked, IReadOnlyList<string> known)
        {
            return "there is no work type \"" + asked + "\". Work types: " + string.Join(", ", known);
        }

        public static string? Refusal(WorkFacts facts)
        {
            return facts.CannotDo ? facts.Colonist + " cannot do " + facts.WorkType + " work" : null;
        }

        public static string Done(WorkFacts facts)
        {
            string work = facts.Colonist + "'s " + facts.WorkType + " work";
            if (facts.Priority == 0)
                return facts.PriorityBefore == 0 ? work + " is already off" : "turned " + work + " off";
            string done;
            if (facts.PriorityBefore == facts.Priority)
                done = work + " is already priority " + facts.Priority;
            else if (facts.PriorityBefore == 0)
                done = "turned on " + work + " at priority " + facts.Priority;
            else
                done = "set " + work + " to priority " + facts.Priority;
            if (TurnsOnManualPriorities(facts))
                return done + "; turned on manual priorities, so every colonist now does work in the order of its numbers";
            return facts.ManualPriorities ? done : done + "; manual priorities are off in this game, so all work that is on runs at priority 3";
        }

        public static bool TurnsOnManualPriorities(WorkFacts facts)
        {
            return !facts.ManualPriorities && facts.Priority != 0 && facts.Priority != 3;
        }
    }
}
