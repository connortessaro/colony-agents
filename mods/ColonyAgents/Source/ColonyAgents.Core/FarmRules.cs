using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record GrowerCandidate(string Name, int PlantsSkill, bool CanGrow);

    public static class FarmRules
    {
        public static string LookResult(IReadOnlyList<SoilPatch> patches)
        {
            if (patches.Count == 0)
                return "you have seen no fertile soil within " + SoilFinder.MostCellsAway + " cells with room for a farm";
            return "fertile soil near you, best first: " + string.Join("; ", patches.Select(Describe)) + ". zone growing over one of them makes a farm";
        }

        public static string Started(SoilPatch patch, string plantLabel, string? grower)
        {
            string started = "started the colony farm: a growing zone of " + patch.UsableCells + " cells from " + Span(patch) + ", " + patch.CellsAway + " cells away, for " + plantLabel;
            return started + (grower == null
                ? "; nobody in the colony can do Growing work, so nobody will sow it"
                : "; " + grower + " now does Growing work first");
        }

        public static string AlreadyHaveFarm(int cells, int cellX, int cellZ)
        {
            return "the colony already has a farm: a growing zone of " + cells + " cells at (" + cellX + "," + cellZ + ")";
        }

        public static string? BestGrower(IEnumerable<GrowerCandidate> colonists)
        {
            return colonists
                .Where(colonist => colonist.CanGrow)
                .OrderByDescending(colonist => colonist.PlantsSkill)
                .Select(colonist => colonist.Name)
                .FirstOrDefault();
        }

        private static string Describe(SoilPatch patch)
        {
            return Span(patch) + ", " + patch.UsableCells + " of " + SoilFinder.Side * SoilFinder.Side + " cells, " + patch.CellsAway + " cells away";
        }

        private static string Span(SoilPatch patch)
        {
            return "(" + patch.FromX + "," + patch.FromZ + ") to (" + patch.ToX + "," + patch.ToZ + ")";
        }
    }

    public static class ExperimentTools
    {
        public const string LookSoil = "look_soil";
        public const string StartFarm = "start_farm";

        public static IReadOnlyList<string> Keep(IReadOnlyList<string> offered, bool offerLookSoil, bool offerStartFarm)
        {
            return offered
                .Where(name => (name != LookSoil || offerLookSoil) && (name != StartFarm || offerStartFarm))
                .ToList();
        }
    }
}
