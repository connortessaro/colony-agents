using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record FoodStack(int Count, double Nutrition, bool IsMeal, bool HumanEdible, bool Fogged, bool Forbidden, bool Spoiled);

    public sealed record FoodSupply(double UsableNutrition, double ForbiddenNutrition, int UsableMeals)
    {
        public static FoodSupply Count(IEnumerable<FoodStack> stacks)
        {
            List<FoodStack> edible = stacks.Where(stack => stack.HumanEdible && !stack.Fogged && !stack.Spoiled).ToList();
            List<FoodStack> usable = edible.Where(stack => !stack.Forbidden).ToList();
            return new FoodSupply(
                usable.Sum(stack => stack.Nutrition),
                edible.Where(stack => stack.Forbidden).Sum(stack => stack.Nutrition),
                usable.Where(stack => stack.IsMeal).Sum(stack => stack.Count));
        }
    }
}
