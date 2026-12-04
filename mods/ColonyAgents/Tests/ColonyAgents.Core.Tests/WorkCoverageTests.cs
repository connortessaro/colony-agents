using System.Collections.Generic;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class WorkCoverageTests
    {
        private static IReadOnlyList<WorkPriorityReading> Colonist(params WorkPriorityReading[] work)
        {
            return work;
        }

        [Fact]
        public void AWorkTypeEveryAbleColonistHasOffIsListed()
        {
            var anna = Colonist(new WorkPriorityReading("Growing", 0, false), new WorkPriorityReading("Cooking", 1, false));
            var shad = Colonist(new WorkPriorityReading("Growing", 0, false), new WorkPriorityReading("Cooking", 0, false));
            Assert.Equal(new[] { "Growing" }, WorkCoverage.NobodyHasOn(new[] { anna, shad }));
        }

        [Fact]
        public void AWorkTypeOneColonistHasOnIsNotListed()
        {
            var anna = Colonist(new WorkPriorityReading("Growing", 3, false));
            var shad = Colonist(new WorkPriorityReading("Growing", 0, false));
            Assert.Empty(WorkCoverage.NobodyHasOn(new[] { anna, shad }));
        }

        [Fact]
        public void AWorkTypeNobodyCanDoIsNotListed()
        {
            var anna = Colonist(new WorkPriorityReading("Art", 0, true));
            var shad = Colonist(new WorkPriorityReading("Art", 0, true));
            Assert.Empty(WorkCoverage.NobodyHasOn(new[] { anna, shad }));
        }

        [Fact]
        public void OnlyColonistsWhoCanDoTheWorkCount()
        {
            var anna = Colonist(new WorkPriorityReading("Hunting", 0, true));
            var shad = Colonist(new WorkPriorityReading("Hunting", 0, false));
            Assert.Equal(new[] { "Hunting" }, WorkCoverage.NobodyHasOn(new[] { anna, shad }));
        }

        [Fact]
        public void NoColonistsListsNothing()
        {
            Assert.Empty(WorkCoverage.NobodyHasOn(new IReadOnlyList<WorkPriorityReading>[0]));
        }

        [Fact]
        public void TheBestSkilledColonistTakesTheWork()
        {
            var best = WorkCoverage.BestSkilled(new[] { new SkilledColonist(7, 4), new SkilledColonist(3, 9), new SkilledColonist(5, 2) });
            Assert.Equal(3, best!.Id);
        }

        [Fact]
        public void EqualSkillGoesToTheLowestId()
        {
            var best = WorkCoverage.BestSkilled(new[] { new SkilledColonist(7, 5), new SkilledColonist(3, 5) });
            Assert.Equal(3, best!.Id);
        }

        [Fact]
        public void NobodyToPickGivesNull()
        {
            Assert.Null(WorkCoverage.BestSkilled(new SkilledColonist[0]));
        }

        [Fact]
        public void OnlyFoodWorkIsCoveredAndInTheOrderTheColonyNeedsIt()
        {
            Assert.Equal(new[] { "Cooking", "Growing", "PlantCutting" },
                WorkCoverage.FoodWorkToCover(new[] { "Art", "PlantCutting", "Growing", "Cooking", "Hauling" }));
        }
    }
}
