using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record FoodWithinReach(string Label, bool Forbidden, bool Corpse, bool Raw);

    public sealed record EatFacts(IReadOnlyList<FoodWithinReach> Food, int FoodPercent, int RawFoodOnlyBelowPercent);

    public static class EatRules
    {
        public static string NoFoodOnTheMap()
        {
            return "";
        }

        public static string OnlyForbiddenFood(string label)
        {
            return "";
        }

        public static string OnlyCorpses()
        {
            return "";
        }

        public static string OnlyRawFood(string label, int rawFoodOnlyBelowPercent, int foodPercent)
        {
            return "";
        }

        public static string Refusal(EatFacts facts)
        {
            return "";
        }
    }
}
