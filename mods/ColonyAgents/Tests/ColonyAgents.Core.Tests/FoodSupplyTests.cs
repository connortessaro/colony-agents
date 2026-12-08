using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class FoodSupplyTests
    {
        private static FoodStack Rice(int count) => new FoodStack(count, Nutrition: count * 0.05, IsMeal: false, HumanEdible: true, Fogged: false, Forbidden: false, Spoiled: false);

        private static FoodStack Meals(int count) => new FoodStack(count, Nutrition: count * 0.9, IsMeal: true, HumanEdible: true, Fogged: false, Forbidden: false, Spoiled: false);

        [Fact]
        public void ForbiddenMealsAreForbiddenFoodAndNeitherUsableFoodNorUsableMeals()
        {
            FoodSupply supply = FoodSupply.Count(new[] { Rice(20), Meals(10) with { Forbidden = true } });

            Assert.Equal(1.0, supply.UsableNutrition, 3);
            Assert.Equal(9.0, supply.ForbiddenNutrition, 3);
            Assert.Equal(0, supply.UsableMeals);
        }

        [Fact]
        public void FoggedAndSpoiledFoodCountsNowhereEvenWhenForbidden()
        {
            FoodSupply supply = FoodSupply.Count(new[]
            {
                Meals(10) with { Fogged = true },
                Meals(10) with { Spoiled = true },
                Meals(10) with { Fogged = true, Forbidden = true },
                Meals(10) with { Spoiled = true, Forbidden = true },
            });

            Assert.Equal(new FoodSupply(0, 0, 0), supply);
        }

        [Fact]
        public void FoodPeopleCannotEatCountsNowhere()
        {
            FoodStack kibble = Rice(50) with { HumanEdible = false };

            Assert.Equal(new FoodSupply(0, 0, 0), FoodSupply.Count(new[] { kibble, kibble with { Forbidden = true } }));
        }

        [Fact]
        public void UsableMealsCountMealsAndUsableNutritionCountsAllUsableFood()
        {
            FoodSupply supply = FoodSupply.Count(new[] { Meals(4), Meals(2), Rice(20) });

            Assert.Equal(6, supply.UsableMeals);
            Assert.Equal(6.4, supply.UsableNutrition, 3);
            Assert.Equal(0, supply.ForbiddenNutrition);
        }

        [Fact]
        public void NoStacksMeansNoFood()
        {
            Assert.Equal(new FoodSupply(0, 0, 0), FoodSupply.Count(new FoodStack[0]));
        }
    }
}
