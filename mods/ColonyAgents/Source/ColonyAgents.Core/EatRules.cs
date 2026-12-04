using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record FoodWithinReach(string Label, bool Forbidden, bool Corpse, bool Raw);

    public sealed record EatFacts(IReadOnlyList<FoodWithinReach> Food, int FoodPercent, int RawFoodOnlyBelowPercent);

    public static class EatRules
    {
        public static string NoFoodOnTheMap()
        {
            return "there is no food on the map you can reach";
        }

        public static string OnlyForbiddenFood(string label)
        {
            return "the only food you can reach is forbidden: " + label + ". Allow it first";
        }

        public static string OnlyCorpses()
        {
            return "the only food you can reach is unbutchered corpses. Queue a butcher bill first";
        }

        public static string OnlyRawFood(string label, int rawFoodOnlyBelowPercent, int foodPercent)
        {
            return "the only food you can reach is raw: " + label + ". You eat raw food only below " + rawFoodOnlyBelowPercent + " food. You are at " + foodPercent;
        }

        public static string Refusal(EatFacts facts)
        {
            if (facts.Food.Count == 0)
                return NoFoodOnTheMap();
            List<FoodWithinReach> allowed = facts.Food.Where(food => !food.Forbidden).ToList();
            if (allowed.Count == 0)
                return OnlyForbiddenFood(facts.Food[0].Label);
            List<FoodWithinReach> notCorpses = allowed.Where(food => !food.Corpse).ToList();
            if (notCorpses.Count == 0)
                return OnlyCorpses();
            if (notCorpses.All(food => food.Raw) && facts.FoodPercent >= facts.RawFoodOnlyBelowPercent)
                return OnlyRawFood(notCorpses[0].Label, facts.RawFoodOnlyBelowPercent, facts.FoodPercent);
            return "there is no food you can reach";
        }
    }
}
