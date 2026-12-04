using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class EatRulesTests
    {
        private const string OldText = "there is no food you can reach";
        private const string RawHareMeatAt34 = "the only food you can reach is raw: hare meat. You eat raw food only below 12 food. You are at 34";
        private const string OnlyCorpses = "the only food you can reach is unbutchered corpses, and they must be butchered first";

        private static readonly FoodWithinReach HareMeat = new FoodWithinReach("hare meat", Corpse: false, Raw: true);
        private static readonly FoodWithinReach HareCorpse = new FoodWithinReach("hare (dead)", Corpse: true, Raw: true);
        private static readonly FoodWithinReach SimpleMeal = new FoodWithinReach("meal (simple)", Corpse: false, Raw: false);

        [Fact]
        public void NoFoodOnTheMapIsRefused()
        {
            Assert.Equal("there is no food on the map you can reach", EatRules.NoFoodOnTheMap());
        }

        [Fact]
        public void FoodThatIsAllCorpsesIsRefusedWithoutAskingTheColonistToQueueABill()
        {
            Assert.Equal(OnlyCorpses, EatRules.OnlyCorpses());
            Assert.DoesNotContain("bill", EatRules.OnlyCorpses());
        }

        [Fact]
        public void FoodThatIsAllRawIsRefusedWithTheFoodLevelItNeeds()
        {
            Assert.Equal(RawHareMeatAt34, EatRules.OnlyRawFood("hare meat", 12, 34));
        }

        [Fact]
        public void NoFoodWithinReachSaysThereIsNoFoodOnTheMap()
        {
            Assert.Equal("there is no food on the map you can reach", EatRules.Refusal(FoodAt(34)));
        }

        [Fact]
        public void CorpsesAreReportedBeforeRawFood()
        {
            Assert.Equal(OnlyCorpses, EatRules.Refusal(FoodAt(34, HareCorpse)));
        }

        [Fact]
        public void RawFoodBesideACorpseIsStillNamed()
        {
            Assert.Equal(RawHareMeatAt34, EatRules.Refusal(FoodAt(34, HareCorpse, HareMeat)));
            Assert.Equal(OldText, EatRules.Refusal(FoodAt(11, HareCorpse, HareMeat)));
        }

        [Fact]
        public void RawFoodIsTheCauseFromTheFoodLevelWhereTheGameStopsEatingRaw()
        {
            Assert.Equal("the only food you can reach is raw: hare meat. You eat raw food only below 12 food. You are at 12", EatRules.Refusal(FoodAt(12, HareMeat)));
            Assert.Equal(OldText, EatRules.Refusal(FoodAt(11, HareMeat)));
        }

        [Fact]
        public void AnyOtherFoodKeepsTheOldText()
        {
            Assert.Equal(OldText, EatRules.Refusal(FoodAt(34, HareMeat, SimpleMeal)));
            Assert.Equal(OldText, EatRules.Refusal(FoodAt(34, SimpleMeal)));
        }

        private static EatFacts FoodAt(int foodPercent, params FoodWithinReach[] food)
        {
            return new EatFacts(food, foodPercent, RawFoodOnlyBelowPercent: 12);
        }
    }
}
