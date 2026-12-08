using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class BillRulesTests
    {
        private static readonly string[] CampfireRecipes = { "cook simple meal", "cook 4 simple meals", "make pemmican", "burn apparel" };

        private static readonly string[] CraftingSpotRecipes = { "make tribalwear", "make short bow", "make recurve bow", "make greatbow", "make stone arrows x10", "make steel arrows x10" };

        private static BillFacts SimpleMeal() => new BillFacts(
            Recipe: "cook simple meal", Bench: "Campfire", BenchX: 60, BenchZ: 95,
            Unlocked: true, NeedsResearch: "", BillsOnBench: 0,
            WorkType: "Cooking", NobodyCanDoWork: false, NobodyHasWorkOn: false,
            Skill: "Cooking", SkillNeeded: 0, BestSkillLevel: 3,
            MissingIngredients: new MissingIngredient[0]);

        [Fact]
        public void RecipeNamesMatchWhateverTheCaseSpacesOrUnderscores()
        {
            Assert.Equal(new[] { "cook simple meal" }, NameMatching.Matching("Cook_Simple_Meal", CampfireRecipes));
            Assert.Equal(new[] { "cook simple meal" }, NameMatching.Matching("  COOK SIMPLE MEAL ", CampfireRecipes));
            Assert.Equal(new[] { "make tribalwear" }, NameMatching.Matching("make tribal wear", CraftingSpotRecipes));
        }

        [Fact]
        public void PartOfANameMatchesWhenOnlyOneRecipeHasIt()
        {
            Assert.Equal(new[] { "make tribalwear" }, NameMatching.Matching("tribal wear", CraftingSpotRecipes));
            Assert.Equal(new[] { "make short bow" }, NameMatching.Matching("short bow", CraftingSpotRecipes));
            Assert.Equal(new[] { "make stone arrows x10" }, NameMatching.Matching("stone arrows", CraftingSpotRecipes));
            Assert.Equal(new[] { "butcher creature" }, NameMatching.Matching("butcher", new[] { "butcher creature", "make kibble" }));
        }

        [Fact]
        public void PartThatEndsJustOneNameWinsOverNamesThatOnlyContainIt()
        {
            Assert.Equal(new[] { "cook simple meal" }, NameMatching.Matching("simple meal", CampfireRecipes));
        }

        [Fact]
        public void PartSharedBySeveralRecipesMatchesThemAll()
        {
            Assert.Equal(new[] { "make short bow", "make recurve bow", "make greatbow" }, NameMatching.Matching("bow", CraftingSpotRecipes));
            Assert.Equal(new[] { "make stone arrows x10", "make steel arrows x10" }, NameMatching.Matching("arrows", CraftingSpotRecipes));
        }

        [Fact]
        public void NameNoRecipeHasMatchesNothing()
        {
            Assert.Empty(NameMatching.Matching("make sword", CraftingSpotRecipes));
            Assert.Empty(NameMatching.Matching(" _ ", CraftingSpotRecipes));
        }

        [Fact]
        public void BenchNamesMatchTheSameWay()
        {
            string[] benches = { "Campfire", "Crafting spot", "Butcher spot" };
            Assert.Equal(new[] { "Crafting spot" }, NameMatching.Matching("crafting_spot", benches));
            Assert.Equal(new[] { "Campfire" }, NameMatching.Matching("fire", benches));
            Assert.Equal(new[] { "Crafting spot", "Butcher spot" }, NameMatching.Matching("spot", benches));
        }

        [Fact]
        public void BadBenchNamesAreRefusedWithTheBenchesOnTheMap()
        {
            Assert.Equal("there is no bench on the map to queue a bill at; build a campfire, crafting_spot or butcher_spot first", BillRules.NoBench);
            Assert.Equal("there is no bench \"stove\" on the map. Benches: Campfire, Crafting spot",
                BillRules.NoSuchBench("stove", new[] { "Campfire", "Crafting spot" }));
            Assert.Equal("\"spot\" matches more than one bench: Crafting spot, Butcher spot. Name one",
                BillRules.SeveralBenches("spot", new[] { "Crafting spot", "Butcher spot" }));
        }

        [Fact]
        public void BadRecipeNamesAreRefusedWithTheRecipesTheBenchOffers()
        {
            Assert.Equal("the Campfire has no recipe \"fine meal\". It offers: cook simple meal, burn apparel",
                BillRules.NoSuchRecipe("fine meal", "Campfire", new[] { "cook simple meal", "burn apparel" }));
            Assert.Equal("the Campfire has no recipe \"fine meal\". It offers nothing the colony can make yet",
                BillRules.NoSuchRecipe("fine meal", "Campfire", new string[0]));
            Assert.Equal("\"bow\" matches more than one recipe at the Crafting spot: make short bow, make recurve bow. Name one",
                BillRules.SeveralRecipes("bow", "Crafting spot", new[] { "make short bow", "make recurve bow" }));
        }

        [Fact]
        public void RecipeThatIsNotUnlockedNamesTheResearchItNeeds()
        {
            Assert.Equal("make pemmican is not unlocked yet: it needs the research Pemmican",
                BillRules.Refusal(SimpleMeal() with { Recipe = "make pemmican", Unlocked = false, NeedsResearch = "Pemmican" }));
            Assert.Equal("make pemmican is not unlocked yet",
                BillRules.Refusal(SimpleMeal() with { Recipe = "make pemmican", Unlocked = false }));
        }

        [Fact]
        public void FullBenchIsRefused()
        {
            Assert.Equal("the Campfire already holds 15 bills, the most it can",
                BillRules.Refusal(SimpleMeal() with { BillsOnBench = BillRules.MostBillsPerBench }));
            Assert.Null(BillRules.Refusal(SimpleMeal() with { BillsOnBench = BillRules.MostBillsPerBench - 1 }));
        }

        [Fact]
        public void ColonistWhoCannotDoTheWorkIsRefused()
        {
            Assert.Equal("nobody in the colony can do Cooking work, so nobody can cook simple meal",
                BillRules.Refusal(SimpleMeal() with { NobodyCanDoWork = true }));
        }

        [Fact]
        public void TooLowASkillIsRefusedWithBothNumbers()
        {
            Assert.Equal("nobody in the colony has the Cooking skill for cook fine meal: it needs 6, the best is 3",
                BillRules.Refusal(SimpleMeal() with { Recipe = "cook fine meal", SkillNeeded = 6 }));
            Assert.Null(BillRules.Refusal(SimpleMeal() with { SkillNeeded = 3 }));
        }

        [Fact]
        public void IngredientsThatDoNotExistAreNamed()
        {
            Assert.Equal("cook simple meal needs raw food, and the map has none the colony can use",
                BillRules.Refusal(SimpleMeal() with { MissingIngredients = new[] { new MissingIngredient("raw food", 0) } }));
            Assert.Equal("make thing needs wood and leather, and the map has none the colony can use",
                BillRules.Refusal(SimpleMeal() with
                {
                    Recipe = "make thing",
                    MissingIngredients = new[] { new MissingIngredient("wood", 0), new MissingIngredient("leather", 0) },
                }));
        }

        [Fact]
        public void IngredientsThatExistButAllInUnexploredGroundSayWhere()
        {
            Assert.Equal("butcher creature needs corpses (the map has 2, but all 2 are in unexplored ground)",
                BillRules.Refusal(SimpleMeal() with { Recipe = "butcher creature", MissingIngredients = new[] { new MissingIngredient("corpses", 2) } }));
        }

        [Fact]
        public void EachMissingIngredientIsDescribedOnItsOwnWhenSomeExist()
        {
            Assert.Equal("make thing needs wood (the map has 3, but all 3 are in unexplored ground) and leather (the map has none)",
                BillRules.Refusal(SimpleMeal() with
                {
                    Recipe = "make thing",
                    MissingIngredients = new[] { new MissingIngredient("wood", 3), new MissingIngredient("leather", 0) },
                }));
        }

        [Fact]
        public void BillWithNothingWrongIsNotRefused()
        {
            Assert.Null(BillRules.Refusal(SimpleMeal()));
        }

        [Fact]
        public void QueuedBillSaysWhoDoesIt()
        {
            Assert.Equal("queued cook simple meal once at the Campfire at (60,95); colonists do it as Cooking work",
                BillRules.Queued(SimpleMeal()));
            Assert.Equal("queued cook simple meal once at the Campfire at (60,95); nobody has Cooking work on yet; set_work turns it on",
                BillRules.Queued(SimpleMeal() with { NobodyHasWorkOn = true }));
            Assert.Equal("queued cook simple meal once at the Campfire at (60,95)",
                BillRules.Queued(SimpleMeal() with { WorkType = "" }));
        }

        [Fact]
        public void AStandingBillSaysHowManyItKeepsInStock()
        {
            string queued = BillRules.Queued(SimpleMeal() with { Keep = 10, CountsProduct = true });

            Assert.StartsWith("queued cook simple meal at the Campfire at (60,95) to keep 10 in stock", queued);
            Assert.DoesNotContain("once", queued);
        }

        [Fact]
        public void ABillIsNamedByWhatTheGameCountsInStock()
        {
            Assert.Equal("raw meat", BillRules.ProductName(countedProducts: "raw meat", producedThing: null, recipe: "butcher creature"));
            Assert.Equal("stone blocks", BillRules.ProductName(countedProducts: "stone blocks", producedThing: "granite blocks", recipe: "make granite blocks"));
            Assert.Equal("simple meal", BillRules.ProductName(countedProducts: null, producedThing: "simple meal", recipe: "cook simple meal"));
            Assert.Equal("burn apparel", BillRules.ProductName(countedProducts: "", producedThing: null, recipe: "burn apparel"));
        }

        [Fact]
        public void AStandingButcherBillSaysItKeepsRawMeatInStock()
        {
            string queued = BillRules.Queued(SimpleMeal() with { Recipe = "butcher creature", Product = "raw meat", Keep = 20, CountsProduct = true });

            Assert.Contains("20 raw meat", queued);
        }

        [Fact]
        public void AStandingBillWhoseProductTheGameCannotCountRunsForever()
        {
            Assert.StartsWith("queued butcher creature at the Butcher spot at (60,95) forever, because the game cannot count what it makes",
                BillRules.Queued(SimpleMeal() with { Recipe = "butcher creature", Bench = "Butcher spot", Keep = 10, CountsProduct = false }));
        }

        [Fact]
        public void AStoppedBillNamesTheRecipeAndTheBenchCell()
        {
            string stopped = BillRules.Stopped("make stone arrows x10", "Crafting spot", 131, 111);

            Assert.Contains("make stone arrows x10", stopped);
            Assert.Contains("(131,111)", stopped);
        }

        [Fact]
        public void StoppingABillThatIsNotThereListsTheBillsThatAre()
        {
            string refusal = BillRules.NoBillToStop("make short bow", "Crafting spot", new[] { "make tribalwear", "make stone arrows x10" });

            Assert.Contains("make short bow", refusal);
            Assert.Contains("make tribalwear", refusal);
            Assert.Contains("make stone arrows x10", refusal);
        }

        [Fact]
        public void AskingAgainForAStandingBillChangesIt()
        {
            BillFacts again = SimpleMeal() with { Keep = 20, CountsProduct = true, Changed = true, BillsOnBench = BillRules.MostBillsPerBench };

            Assert.Null(BillRules.Refusal(again));
            Assert.StartsWith("changed cook simple meal at the Campfire at (60,95) to keep 20 in stock", BillRules.Queued(again));
        }

        [Fact]
        public void AStandingBillWaitsForMissingIngredientsInsteadOfBeingRefused()
        {
            BillFacts noFood = SimpleMeal() with { MissingIngredients = new[] { new MissingIngredient("raw food", 0) } };

            Assert.NotNull(BillRules.Refusal(noFood));
            Assert.Null(BillRules.Refusal(noFood with { Keep = 10, CountsProduct = true }));
            Assert.Contains("it waits for raw food", BillRules.Queued(noFood with { Keep = 10, CountsProduct = true }));
        }
    }
}
