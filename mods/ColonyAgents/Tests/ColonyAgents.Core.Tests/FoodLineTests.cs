using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class FoodLineTests
    {
        [Fact]
        public void TheDaysOfFoodCountEveryoneWhoEatsFromTheStores()
        {
            string line = OverseerText.FoodLine(30, 0, 6, new FoodEaters(Colonists: 3, Prisoners: 2, Animals: 0));

            Assert.Contains("5 days", line);
            Assert.Contains("3 colonists", line);
            Assert.Contains("2 prisoners", line);
        }

        [Fact]
        public void TheLineNamesTheAnimalsThatEatStoredFoodAndSaysGrazersAreLeftOut()
        {
            string line = OverseerText.FoodLine(30, 0, 6, new FoodEaters(Colonists: 1, Prisoners: 1, Animals: 2));

            Assert.Contains("1 colonist", line);
            Assert.Contains("1 prisoner", line);
            Assert.Contains("2 animals", line);
            Assert.Contains("graze", line);
        }

        [Fact]
        public void WithOnlyColonistsTheLineNamesNoPrisonersOrAnimals()
        {
            string line = OverseerText.FoodLine(30, 0, 6, new FoodEaters(Colonists: 3, Prisoners: 0, Animals: 0));

            Assert.Contains("3 colonists", line);
            Assert.DoesNotContain("prisoner", line);
            Assert.DoesNotContain("animal", line);
        }

        [Fact]
        public void WithNoFoodLeftTheLineStillSaysWhoNeedsIt()
        {
            string line = OverseerText.FoodLine(0, 0, 6, new FoodEaters(Colonists: 2, Prisoners: 1, Animals: 0));

            Assert.Contains("none left", line);
            Assert.Contains("1 prisoner", line);
        }

        [Fact]
        public void ForbiddenFoodIsCountedApartAndTheLineNamesUnforbid()
        {
            string line = OverseerText.FoodLine(12, 24, 6, new FoodEaters(Colonists: 3, Prisoners: 0, Animals: 0));

            Assert.Contains("about 2 days left", line);
            Assert.Contains("about 4 days", line);
            Assert.Contains("forbidden", line);
            Assert.Contains("unforbid", line);
        }

        [Fact]
        public void WithOnlyForbiddenFoodTheLineSaysNoneLeftAndWhatUnforbidFrees()
        {
            string line = OverseerText.FoodLine(0, 3, 6, new FoodEaters(Colonists: 3, Prisoners: 0, Animals: 0));

            Assert.Contains("none left", line);
            Assert.Contains("less than 1 day", line);
            Assert.Contains("unforbid", line);
        }

        [Fact]
        public void WithoutForbiddenFoodTheLineDoesNotMentionIt()
        {
            string line = OverseerText.FoodLine(12, 0, 6, new FoodEaters(Colonists: 3, Prisoners: 0, Animals: 0));

            Assert.DoesNotContain("forbid", line);
        }
    }
}
