using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record MissingIngredient(string Summary, int OnTheMap);

    public sealed record BillFacts(
        string Recipe,
        string Bench,
        int BenchX,
        int BenchZ,
        bool Unlocked,
        string NeedsResearch,
        int BillsOnBench,
        string WorkType,
        bool NobodyCanDoWork,
        bool NobodyHasWorkOn,
        string Skill,
        int SkillNeeded,
        int BestSkillLevel,
        IReadOnlyList<MissingIngredient> MissingIngredients)
    {
        public int Keep { get; init; }
        public bool CountsProduct { get; init; }
        public string Product { get; init; } = "";
        public bool Changed { get; init; }
    }

    public static class BillRules
    {
        public const int MostBillsPerBench = 15;

        public const string NoBench = "there is no bench on the map to queue a bill at; build a campfire, crafting_spot or butcher_spot first";

        public static string ProductName(string? countedProducts, string? producedThing, string recipe)
        {
            if (!string.IsNullOrEmpty(countedProducts))
                return countedProducts!;
            if (!string.IsNullOrEmpty(producedThing))
                return producedThing!;
            return recipe;
        }

        public static string NoSuchBench(string asked, IReadOnlyList<string> benches)
        {
            return "there is no bench \"" + asked + "\" on the map. Benches: " + string.Join(", ", benches);
        }

        public static string SeveralBenches(string asked, IReadOnlyList<string> matching)
        {
            return "\"" + asked + "\" matches more than one bench: " + string.Join(", ", matching) + ". Name one";
        }

        public static string NoSuchRecipe(string asked, string bench, IReadOnlyList<string> offered)
        {
            string offers = offered.Count == 0 ? "It offers nothing the colony can make yet" : "It offers: " + string.Join(", ", offered);
            return "the " + bench + " has no recipe \"" + asked + "\". " + offers;
        }

        public static string SeveralRecipes(string asked, string bench, IReadOnlyList<string> matching)
        {
            return "\"" + asked + "\" matches more than one recipe at the " + bench + ": " + string.Join(", ", matching) + ". Name one";
        }

        public static string Stopped(string recipe, string bench, int benchX, int benchZ)
        {
            return "stopped " + recipe + " at the " + bench + " at (" + benchX + "," + benchZ + "); colonists no longer make it";
        }

        public static string NoBillToStop(string recipe, string bench, IReadOnlyList<string> billsThere)
        {
            string there = billsThere.Count == 0 ? "it has no bills" : "its bills: " + string.Join(", ", billsThere);
            return "no " + bench + " has a bill for " + recipe + "; " + there;
        }

        public static string? Refusal(BillFacts facts)
        {
            if (!facts.Unlocked)
                return facts.Recipe + " is not unlocked yet" + (facts.NeedsResearch.Length == 0 ? "" : ": it needs the research " + facts.NeedsResearch);
            if (!facts.Changed && facts.BillsOnBench >= MostBillsPerBench)
                return "the " + facts.Bench + " already holds " + facts.BillsOnBench + " bills, the most it can";
            if (facts.WorkType.Length > 0 && facts.NobodyCanDoWork)
                return "nobody in the colony can do " + facts.WorkType + " work, so nobody can " + facts.Recipe;
            if (facts.BestSkillLevel < facts.SkillNeeded)
                return "nobody in the colony has the " + facts.Skill + " skill for " + facts.Recipe + ": it needs " + facts.SkillNeeded + ", the best is " + facts.BestSkillLevel;
            if (facts.Keep == 0 && facts.MissingIngredients.Count > 0)
                return MissingIngredientsRefusal(facts);
            return null;
        }

        private static string MissingIngredientsRefusal(BillFacts facts)
        {
            if (facts.MissingIngredients.All(ingredient => ingredient.OnTheMap == 0))
                return facts.Recipe + " needs " + string.Join(" and ", facts.MissingIngredients.Select(ingredient => ingredient.Summary)) + ", and the map has none the colony can use";
            return facts.Recipe + " needs " + string.Join(" and ", facts.MissingIngredients.Select(DescribeMissing));
        }

        private static string DescribeMissing(MissingIngredient ingredient)
        {
            if (ingredient.OnTheMap == 0)
                return ingredient.Summary + " (the map has none)";
            return ingredient.Summary + " (the map has " + ingredient.OnTheMap + ", but all " + ingredient.OnTheMap + " are in unexplored ground)";
        }

        public static string Queued(BillFacts facts)
        {
            string queued = (facts.Changed ? "changed " : "queued ") + facts.Recipe + (facts.Keep == 0 ? " once" : "")
                + " at the " + facts.Bench + " at (" + facts.BenchX + "," + facts.BenchZ + ")";
            if (facts.Keep > 0)
                queued += facts.CountsProduct ? " to keep " + facts.Keep + (facts.Product.Length > 0 ? " " + facts.Product : "") + " in stock" :" forever, because the game cannot count what it makes";
            if (facts.Keep > 0 && facts.MissingIngredients.Count > 0)
                queued += "; it waits for " + string.Join(" and ", facts.MissingIngredients.Select(ingredient => ingredient.Summary));
            if (facts.WorkType.Length == 0)
                return queued;
            return queued + (facts.NobodyHasWorkOn
                ? "; nobody has " + facts.WorkType + " work on yet; set_work turns it on"
                : "; colonists do it as " + facts.WorkType + " work");
        }
    }
}
