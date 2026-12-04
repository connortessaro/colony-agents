using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record MealStack(int Count, bool Fogged, bool Forbidden, bool NotFresh);

    public static class UsableMeals
    {
        public static int Count(IEnumerable<MealStack> stacks)
        {
            return stacks
                .Where(stack => !stack.Fogged && !stack.Forbidden && !stack.NotFresh)
                .Sum(stack => stack.Count);
        }
    }
}
