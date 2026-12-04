using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record SkilledColonist(int Id, int SkillLevel);

    public static class WorkCoverage
    {
        public const int PriorityForCoveredWork = 2;

        private static readonly string[] FoodWork = { "Cooking", "Growing", "PlantCutting", "Hunting" };

        public static IReadOnlyList<string> NobodyHasOn(IReadOnlyList<IReadOnlyList<WorkPriorityReading>> colonists)
        {
            return colonists
                .SelectMany(work => work)
                .Select(reading => reading.WorkType)
                .Distinct()
                .Where(workType => IsOnForNobodyAble(colonists, workType))
                .ToList();
        }

        public static SkilledColonist? BestSkilled(IEnumerable<SkilledColonist> colonists)
        {
            return colonists.OrderByDescending(colonist => colonist.SkillLevel).ThenBy(colonist => colonist.Id).FirstOrDefault();
        }

        public static IReadOnlyList<string> FoodWorkToCover(IEnumerable<string> nobodyHasOn)
        {
            var uncovered = new HashSet<string>(nobodyHasOn);
            return FoodWork.Where(uncovered.Contains).ToList();
        }

        private static bool IsOnForNobodyAble(IReadOnlyList<IReadOnlyList<WorkPriorityReading>> colonists, string workType)
        {
            List<WorkPriorityReading> able = colonists
                .Select(work => work.FirstOrDefault(reading => reading.WorkType == workType))
                .Where(reading => reading != null && !reading.CannotDo)
                .ToList()!;
            return able.Count > 0 && able.All(reading => reading.Priority == 0);
        }
    }
}
