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
        [InlineData("Camler, Brave (hostile) at (136,103), 1 cell away", "Camler, Brave")]
        [InlineData("Lee-Enfield (normal) (.303 British) (item) at (114,107), 5 cells away", "Lee-Enfield (normal) (.303 British)")]
        [InlineData("Packaged survival meal x10 (item) at (122,131), (123,132), 3 to 4 cells away", "Packaged survival meal")]
        public void ALabelCopiedFromThePromptLosesItsCellStackCountAndKind(string asked, string expected)
        {
            Assert.Equal(expected, NameMatching.WithoutCellAndStackCount(asked));
        }

        [Theory]
        [InlineData("Gray, Vengeful (hostile)")]
        [InlineData("Gray, Vengeful (hostile) at (114,109)")]
        [InlineData("Gray, Vengeful (hostile) at (114,109), 1 cell away")]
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

        private static readonly Person Vaegirt = new Person(1, "Vaegirt", "Vaegirt, Officer");
        private static readonly Person Xu = new Person(2, "Xu", "Xu, Housemate");

        [Theory]
        [InlineData("Vaegirt, Officer")]
        [InlineData("Vaegirt, Officer (colonist) at (124,120)")]
        [InlineData("Vaegirt, Officer (colonist) at (124,120), 3 cells away")]
        [InlineData("vaegirt, officer")]
        [InlineData("Vaegirt")]
        [InlineData("Vaegirt (colonist)")]
        [InlineData("Vaeg")]
        public void APersonIsFoundByTheLabelThePromptShowsOrByTheirName(string asked)
        {
            Assert.Equal(new PersonFound(Vaegirt), NameMatching.FindPerson(asked, new[] { Xu, Vaegirt }));
        }

        [Fact]
        public void ALabelPicksThePersonAmongTwoWhoShareAName()
        {
            var cook = new Person(1, "Bo", "Bo, Cook");
            var raider = new Person(2, "Bo", "Bo, Raider");

            Assert.Equal(new PersonFound(raider), NameMatching.FindPerson("Bo, Raider", new[] { cook, raider }));
            Assert.Equal(new PersonFound(cook), NameMatching.FindPerson("Bo", new[] { cook, raider }));
        }

        [Fact]
        public void ANameThatFitsTwoPeopleNamesBoth()
        {
            var ann = new Person(1, "Ann", "Ann, Cook");
            var annabel = new Person(2, "Annabel", "Annabel, Miner");

            SeveralFound several = Assert.IsType<SeveralFound>(NameMatching.FindPerson("An", new[] { ann, annabel }));

            Assert.Equal(new[] { "Ann", "Annabel" }, several.Names);
        }

        [Theory]
        [InlineData("Zed")]
        [InlineData("Xu, Officer")]
        public void SomeoneWhoIsNotThereIsNotFound(string asked)
        {
            Assert.IsType<NobodyFound>(NameMatching.FindPerson(asked, new[] { Xu, Vaegirt }));
        }

        [Theory]
        [InlineData("Crafting spot at (124,126)")]
        [InlineData("crafting spot at ( 124 , 126 )")]
        [InlineData("Crafting spot")]
        public void ABenchNameCopiedWithItsCellStillMatchesTheBench(string asked)
        {
            Assert.Equal(new[] { "Crafting spot" }, NameMatching.Matching(asked, new[] { "Crafting spot", "Butcher spot" }));
        }

    }
}
