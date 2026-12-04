using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class UsableMealsTests
    {
        [Fact]
        public void EveryMealInAFreshOpenStackCounts()
        {
            var stacks = new[]
            {
                new MealStack(Count: 4, Fogged: false, Forbidden: false, NotFresh: false),
                new MealStack(Count: 2, Fogged: false, Forbidden: false, NotFresh: false),
            };

            Assert.Equal(6, UsableMeals.Count(stacks));
        }

        [Fact]
        public void ForbiddenFoggedAndNotFreshStacksDoNotCount()
        {
            var stacks = new[]
            {
                new MealStack(Count: 3, Fogged: false, Forbidden: false, NotFresh: false),
                new MealStack(Count: 10, Fogged: false, Forbidden: true, NotFresh: false),
                new MealStack(Count: 20, Fogged: true, Forbidden: false, NotFresh: false),
                new MealStack(Count: 30, Fogged: false, Forbidden: false, NotFresh: true),
            };

            Assert.Equal(3, UsableMeals.Count(stacks));
        }

        [Fact]
        public void NoStacksMeansNoMeals()
        {
            Assert.Equal(0, UsableMeals.Count(new MealStack[0]));
        }
    }
}
