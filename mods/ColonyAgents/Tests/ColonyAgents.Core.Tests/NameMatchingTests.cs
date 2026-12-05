using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class NameMatchingTests
    {
        [Theory]
        [InlineData("Wood x10", "Wood")]
        [InlineData("Arrow (stone) x40", "Arrow (stone)")]
        [InlineData("Steel", "Steel")]
        [InlineData("Wood x", "Wood x")]
        [InlineData("Box x2y", "Box x2y")]
        [InlineData("x5", "x5")]
        [InlineData("  Wood x10  ", "Wood")]
        [InlineData("Ostrich at (124,94)", "Ostrich")]
        [InlineData("Wood x40 at (160,136)", "Wood")]
        [InlineData("wild boar at ( 3 , -4 )", "wild boar")]
        [InlineData("at (1,2)", "at (1,2)")]
        [InlineData("Rat (animal) at (110,123)", "Rat")]
        [InlineData("Rat (animal)", "Rat")]
        [InlineData("Rat (Animal) at (110,123)", "Rat")]
        [InlineData("Ibex ram (animal) at (118,142)", "Ibex ram")]
        [InlineData("Hare (dead) (item) at (128,114)", "Hare (dead)")]
        [InlineData("Plasteel knife (normal 96%) (item) at (125,113)", "Plasteel knife (normal 96%)")]
        [InlineData("Oak tree (tree) at (59,97)", "Oak tree")]
        [InlineData("Olive (colonist) at (62,99)", "Olive")]
        [InlineData("Raider (hostile) at (59,97)", "Raider")]
        [InlineData("Trader (visitor) at (59,93)", "Trader")]
        [InlineData("Campfire (building) at (61,95)", "Campfire")]
        [InlineData("Steel x75 (item) at (61,95)", "Steel")]
        [InlineData("Steel (item) x75 at (61,95)", "Steel")]
        [InlineData("Steel x75 (item)", "Steel")]
        [InlineData("Steel (item) x75", "Steel")]
        public void ALabelCopiedFromThePromptLosesItsCellStackCountAndKind(string asked, string expected)
        {
            Assert.Equal(expected, NameMatching.WithoutCellAndStackCount(asked));
        }

        [Theory]
        [InlineData("Gray, Vengeful (hostile)")]
        [InlineData("Gray, Vengeful (hostile) at (114,109)")]
        [InlineData("Gray, Vengeful")]
        [InlineData("Gray")]
        [InlineData("gray")]
        public void ARaiderIsFoundByTheLabelInTheTextOrByTheShortName(string asked)
        {
            Assert.True(NameMatching.AskedForThing(asked, new[] { "Gray, Vengeful", "Gray", "human" }));
        }

        [Theory]
        [InlineData("Lee-Enfield (normal)")]
        [InlineData("Lee-Enfield (normal) (.303 British)")]
        [InlineData("Lee-Enfield")]
        public void AWeaponIsFoundWhenTheAskedLabelLeavesOffTrailingParts(string asked)
        {
            Assert.True(NameMatching.AskedForThing(asked, new[] { "Lee-Enfield (normal) (.303 British)", "Lee-Enfield (normal) (.303 British)", "Lee-Enfield" }));
        }

        [Theory]
        [InlineData("Lee")]
        [InlineData("Lee-Enfield (good)")]
        public void APartOfAWordOrAnotherQualityDoesNotFindTheWeapon(string asked)
        {
            Assert.False(NameMatching.AskedForThing(asked, new[] { "Lee-Enfield (normal) (.303 British)", "Lee-Enfield (normal) (.303 British)", "Lee-Enfield" }));
        }

        [Fact]
        public void AnotherRaidersLabelDoesNotFindThisRaider()
        {
            Assert.False(NameMatching.AskedForThing("Val, Chief (hostile)", new[] { "Gray, Vengeful", "Gray", "human" }));
        }

        [Theory]
        [InlineData("Crafting spot (building) at (124,126)", "Crafting spot")]
        [InlineData("Campfire (building)", "Campfire")]
        [InlineData("cook simple meal x4 (item) at (118,112)", "cook simple meal x4")]
        public void ANameCopiedWithItsKindInParenthesesStillMatches(string asked, string name)
        {
            Assert.Equal(new[] { name }, NameMatching.Matching(asked, new[] { name, "Butcher spot" }));
            Assert.True(NameMatching.Same(asked, name));
        }

        [Theory]
        [InlineData("Crafting spot at (124,126)")]
        [InlineData("crafting spot at ( 124 , 126 )")]
        [InlineData("Crafting spot")]
        public void ABenchNameCopiedWithItsCellStillMatchesTheBench(string asked)
        {
            Assert.Equal(new[] { "Crafting spot" }, NameMatching.Matching(asked, new[] { "Crafting spot", "Butcher spot" }));
        }

        [Fact]
        public void AnUnknownColonistIsRefusedWithTheColonistsThatExist()
        {
            string refusal = NameMatching.NoColonistNamed("Bob", new[] { "Anna", "Tom" });

            Assert.Contains("Bob", refusal);
            Assert.Contains("Anna", refusal);
            Assert.Contains("Tom", refusal);
        }
    }
}
