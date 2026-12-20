using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record WorkFacts(string WorkType, int Priority, int PriorityBefore, bool CannotDo);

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
            return facts.CannotDo ? "you are incapable of " + facts.WorkType + " work" : null;
        }

        public static string Done(WorkFacts facts)
        {
            if (facts.Priority == 0)
                return facts.PriorityBefore == 0 ? "you already do no " + facts.WorkType + " work" : "you stopped doing " + facts.WorkType + " work";
            if (facts.PriorityBefore == facts.Priority)
                return "your " + facts.WorkType + " work is already priority " + facts.Priority;
            if (facts.PriorityBefore == 0)
                return "you took up " + facts.WorkType + " work at priority " + facts.Priority;
            return "set your " + facts.WorkType + " work from priority " + facts.PriorityBefore + " to " + facts.Priority;
        }
    }
}
