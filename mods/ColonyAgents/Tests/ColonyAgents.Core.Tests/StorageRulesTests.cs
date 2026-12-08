using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class StorageRulesTests
    {
        private static readonly string[] Stockpiles = { "Stockpile zone 1", "Stockpile zone 12" };

        private static readonly string[] Categories = { "foods", "manufactured", "raw resources", "items", "weapons", "apparel", "chunks", "corpses", "meals", "raw food", "medicine" };

        private static readonly string[] Things = { "simple meal", "fine meal", "medicine", "herbal medicine", "steel", "wood", "glass" };

        private static CategoryAccepts Category(string label, Acceptance state, params CategoryAccepts[] children)
        {
            return new CategoryAccepts(label, state) { Children = children };
        }

        private static readonly CategoryAccepts AllFoods = Category("foods", Acceptance.All, Category("meals", Acceptance.All), Category("raw food", Acceptance.All));
        private static readonly CategoryAccepts NoFoods = Category("foods", Acceptance.None, Category("meals", Acceptance.None), Category("raw food", Acceptance.None));
        private static readonly CategoryAccepts OnlyMealsOfFoods = Category("foods", Acceptance.Some, Category("meals", Acceptance.All), Category("raw food", Acceptance.None));

        private static CategoryAccepts[] Tree(CategoryAccepts foods, Acceptance others, Acceptance chunksAndCorpses)
        {
            return new[]
            {
                foods,
                Category("manufactured", others),
                Category("raw resources", others),
                Category("weapons", others),
                Category("apparel", others),
                Category("chunks", chunksAndCorpses),
                Category("corpses", chunksAndCorpses),
            };
        }

        [Fact]
        public void AStockpileIsPickedByItsExactLabelInAnyCase()
        {
            Assert.Equal(new ZonePicked("Stockpile zone 1"), StorageRules.PickZone("stockpile ZONE 1", Stockpiles, "stockpile"));
        }

        [Fact]
        public void AnUnknownStockpileIsRefusedWithTheStockpilesListed()
        {
            ZoneNotPicked refused = Assert.IsType<ZoneNotPicked>(StorageRules.PickZone("Stockpile zone 2", Stockpiles, "stockpile"));

            Assert.Contains("Stockpile zone 2", refused.Reason);
            Assert.Contains("Stockpile zone 1", refused.Reason);
            Assert.Contains("Stockpile zone 12", refused.Reason);
        }

        [Fact]
        public void APartOfALabelPicksNoZone()
        {
            Assert.IsType<ZoneNotPicked>(StorageRules.PickZone("Stockpile", Stockpiles, "stockpile"));
            Assert.IsType<ZoneNotPicked>(StorageRules.PickZone("Stockpile zone", new[] { "Stockpile zone 12" }, "stockpile"));
        }

        [Fact]
        public void WithNoStockpileTheRefusalSaysThereIsNone()
        {
            ZoneNotPicked refused = Assert.IsType<ZoneNotPicked>(StorageRules.PickZone("Stockpile zone 1", Array.Empty<string>(), "stockpile"));

            Assert.Contains("no stockpile", refused.Reason);
        }

        [Fact]
        public void EverythingAndItsSynonymsPickAllStorableThings()
        {
            Assert.IsType<AllStorable>(StorageRules.PickTarget("everything", Categories, Things));
            Assert.IsType<AllStorable>(StorageRules.PickTarget("All", Categories, Things));
        }

        [Fact]
        public void ACategoryIsPickedByItsLabelOrItsSingular()
        {
            Assert.Equal(new StorageCategory("meals"), StorageRules.PickTarget("Meals", Categories, Things));
            Assert.Equal(new StorageCategory("meals"), StorageRules.PickTarget("meal", Categories, Things));
            Assert.Equal(new StorageCategory("foods"), StorageRules.PickTarget("food", Categories, Things));
            Assert.Equal(new StorageCategory("raw food"), StorageRules.PickTarget("raw food", Categories, Things));
        }

        [Fact]
        public void ACategoryWinsOverAThingWithTheSameLabel()
        {
            Assert.Equal(new StorageCategory("medicine"), StorageRules.PickTarget("medicine", Categories, Things));
        }

        [Fact]
        public void AThingIsPickedByItsLabelOrItsPlural()
        {
            Assert.Equal(new StorageThing("simple meal"), StorageRules.PickTarget("Simple meal", Categories, Things));
            Assert.Equal(new StorageThing("fine meal"), StorageRules.PickTarget("fine meals", Categories, Things));
            Assert.Equal(new StorageThing("glass"), StorageRules.PickTarget("glass", Categories, Things));
        }

        [Fact]
        public void APartOfOneLabelPicksIt()
        {
            Assert.Equal(new StorageCategory("raw resources"), StorageRules.PickTarget("resources", Categories, Things));
            Assert.Equal(new StorageThing("herbal medicine"), StorageRules.PickTarget("herbal", Categories, Things));
        }

        [Fact]
        public void APartOfSeveralLabelsNamesThemAll()
        {
            NoStorageTarget none = Assert.IsType<NoStorageTarget>(StorageRules.PickTarget("me", new[] { "meals" }, new[] { "simple meal", "fine meal" }));

            Assert.Contains("meals", none.Candidates);
            Assert.Contains("simple meal", none.Candidates);
            Assert.Contains("fine meal", none.Candidates);
        }

        [Fact]
        public void AnUnknownLabelHasNoCandidates()
        {
            Assert.Empty(Assert.IsType<NoStorageTarget>(StorageRules.PickTarget("plasteel", Categories, Things)).Candidates);
        }

        [Fact]
        public void AnUnstorableNameIsRefusedWithTheCandidatesOrTheCategories()
        {
            string withCandidates = StorageRules.NotStorable("me", new NoStorageTarget(new[] { "meals", "simple meal" }), Categories);
            Assert.Contains("me", withCandidates);
            Assert.Contains("simple meal", withCandidates);

            string withCategories = StorageRules.NotStorable("plasteel", new NoStorageTarget(Array.Empty<string>()), Categories);
            Assert.Contains("plasteel", withCategories);
            Assert.Contains("weapons", withCategories);
            Assert.Contains("corpses", withCategories);
        }

        [Fact]
        public void RulesAndPrioritiesAreReadInAnyCase()
        {
            Assert.True(StorageRules.TryReadRule("ONLY", out StorageRule only));
            Assert.Equal(StorageRule.Only, only);
            Assert.False(StorageRules.TryReadRule("prefer", out _));
            Assert.True(StorageRules.TryReadPriority("Preferred", out StockpilePriority preferred));
            Assert.Equal(StockpilePriority.Preferred, preferred);
            Assert.False(StorageRules.TryReadPriority("unstored", out _));
        }

        [Fact]
        public void PriorityNumbersMatchTheGamesLevels()
        {
            Assert.Equal(1, (int)StockpilePriority.Low);
            Assert.Equal(2, (int)StockpilePriority.Normal);
            Assert.Equal(5, (int)StockpilePriority.Critical);
        }

        [Fact]
        public void AStockpileAcceptingEveryCategorySaysEverything()
        {
            Assert.Equal("everything", StockpileSummary.Text(Tree(AllFoods, Acceptance.All, Acceptance.All)));
        }

        [Fact]
        public void AStockpileAcceptingNoCategorySaysNothing()
        {
            Assert.Equal("nothing", StockpileSummary.Text(Tree(NoFoods, Acceptance.None, Acceptance.None)));
        }

        [Fact]
        public void AFewRefusedCategoriesAreNamedAsTheExceptions()
        {
            string summary = StockpileSummary.Text(Tree(AllFoods, Acceptance.All, Acceptance.None));

            Assert.StartsWith("everything but", summary);
            Assert.Contains("chunks", summary);
            Assert.Contains("corpses", summary);
            Assert.DoesNotContain("foods", summary);
        }

        [Fact]
        public void AFewAcceptedCategoriesAreNamedAsTheOnlyOnes()
        {
            string summary = StockpileSummary.Text(Tree(NoFoods, Acceptance.None, Acceptance.All));

            Assert.StartsWith("only", summary);
            Assert.Contains("chunks", summary);
            Assert.DoesNotContain("foods", summary);
        }

        [Fact]
        public void APartlyAcceptedCategoryIsNamedByItsWholeChildren()
        {
            string onlyMeals = StockpileSummary.Text(Tree(OnlyMealsOfFoods, Acceptance.None, Acceptance.None));
            Assert.Equal("only meals", onlyMeals);

            string allButRawFood = StockpileSummary.Text(Tree(OnlyMealsOfFoods, Acceptance.All, Acceptance.All));
            Assert.Equal("everything but raw food", allButRawFood);
        }

        [Fact]
        public void APartlyAcceptedCategoryWithNoWholeChildSaysSome()
        {
            CategoryAccepts someWeapons = Category("weapons", Acceptance.Some);
            string summary = StockpileSummary.Text(new[] { NoFoods, someWeapons, Category("apparel", Acceptance.None) });

            Assert.Equal("only some weapons", summary);
        }

        [Fact]
        public void TheChangedStockpileIsNamedWithWhatItNowAccepts()
        {
            string done = StorageRules.NowAccepts("Stockpile zone 1", Tree(OnlyMealsOfFoods, Acceptance.None, Acceptance.None));

            Assert.Contains("Stockpile zone 1", done);
            Assert.Contains("only meals", done);
        }

        [Fact]
        public void ThePriorityChangeNamesTheOldAndNewLevels()
        {
            string done = StorageRules.PrioritySet("Stockpile zone 1", StockpilePriority.Normal, StockpilePriority.Important);

            Assert.Contains("Stockpile zone 1", done);
            Assert.Contains("important", done);
            Assert.Contains("normal", done);
        }
    }
}
