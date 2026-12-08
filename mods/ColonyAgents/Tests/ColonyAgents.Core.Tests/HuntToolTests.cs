using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class HuntToolTests
    {
        private static readonly WildAnimal[] NearestTheColonyFirst =
        {
            new WildAnimal("hare", 52, 50, MarkedToHunt: false),
            new WildAnimal("muffalo", 60, 50, MarkedToHunt: false),
            new WildAnimal("hare", 70, 50, MarkedToHunt: false),
            new WildAnimal("muffalo", 120, 50, MarkedToHunt: false),
        };

        private static ColonistAction Typed(string line)
        {
            Assert.True(ActionText.TryParse(line, out ColonistAction? action, out string error), error);
            return action!;
        }

        private static ColonistAction Called(string json)
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("designate", json), ToolSets.Overseer, out ColonistAction? action, out string error), error);
            return action!;
        }

        private static IReadOnlyList<int> Picked(AnimalPick pick) => Assert.IsType<AnimalsPicked>(pick).Indexes;

        private static string Refusal(AnimalPick pick) => Assert.IsType<NoAnimalPicked>(pick).Refusal;

        [Fact]
        public void HuntNeedsOnlyTheAnimalsKind()
        {
            Assert.Equal(new HuntAnimals("hare"), Typed("designate hunt hare"));
            Assert.Equal(new HuntAnimals("wild boar"), Typed("designate hunt wild boar"));
            Assert.Equal(new HuntAnimals("hare"), Called(@"{""work"":""hunt"",""label"":""hare""}"));
        }

        [Fact]
        public void HuntTakesACountAndACellToSearchNear()
        {
            Assert.Equal(new HuntAnimals("hare", Count: 3), Typed("designate hunt hare 3"));
            Assert.Equal(new HuntAnimals("hare", Near: new MapCell(70, 50)), Typed("designate hunt hare 70 50"));
            Assert.Equal(new HuntAnimals("hare", 2, new MapCell(70, 50)), Typed("designate hunt hare 2 70 50"));
            Assert.Equal(new HuntAnimals("hare", 2, new MapCell(70, 50)), Called(@"{""work"":""hunt"",""label"":""hare"",""count"":2,""x"":70,""z"":50}"));
        }

        [Fact]
        public void TheHuntLineReadsBackTheSameOrder()
        {
            foreach (var order in new[] { new HuntAnimals("wild boar"), new HuntAnimals("hare", 3), new HuntAnimals("hare", 1, new MapCell(7, 8)), new HuntAnimals("hare", 4, new MapCell(7, 8)) })
                Assert.Equal(order, Typed(order.Line));
        }

        [Fact]
        public void HuntWithoutALabelOrWithTooManyIsRefused()
        {
            Assert.False(ActionText.TryParse("designate hunt 7 8", out _, out string noLabel));
            Assert.Contains("label", noLabel);
            Assert.False(ToolCallAction.TryMake(new ToolCall("designate", @"{""work"":""hunt"",""label"":""hare"",""count"":50}"), ToolSets.Overseer, out _, out string tooMany));
            Assert.Contains(MarkRules.MostAnimalsToHunt.ToString(), tooMany);
        }

        [Fact]
        public void ChopHarvestAndMineStillNeedACell()
        {
            Assert.Equal(new Designate(WorkToMark.Chop, 60, 95), Typed("designate chop 60 95"));
            Assert.Equal(new Designate(WorkToMark.Mine, 1, 2), Called(@"{""work"":""Mine"",""x"":1,""z"":2}"));
            Assert.False(ActionText.TryParse("designate harvest", out _, out _));
            Assert.False(ToolCallAction.TryMake(new ToolCall("designate", @"{""work"":""chop""}"), ToolSets.Overseer, out _, out _));
        }

        [Fact]
        public void WithoutACellTheHareNearestTheColonyIsPicked()
        {
            Assert.Equal(new[] { 0 }, Picked(MarkRules.PickToHunt(new HuntAnimals("Hares"), NearestTheColonyFirst)));
        }

        [Fact]
        public void ACountPicksThatManyNearestFirstAndSaysWhenThereAreFewer()
        {
            Assert.Equal(new[] { 0, 2 }, Picked(MarkRules.PickToHunt(new HuntAnimals("hare", 2), NearestTheColonyFirst)));

            var pick = Assert.IsType<AnimalsPicked>(MarkRules.PickToHunt(new HuntAnimals("muffalo", 5), NearestTheColonyFirst));
            Assert.Equal(new[] { 1, 3 }, pick.Indexes);
            Assert.Contains("2", pick.Note);
            Assert.Contains("5", pick.Note);
        }

        [Fact]
        public void AnimalsAlreadyMarkedAreSkipped()
        {
            WildAnimal[] firstHareMarked = NearestTheColonyFirst.Select((animal, index) => index == 0 ? animal with { MarkedToHunt = true } : animal).ToArray();

            Assert.Equal(new[] { 2 }, Picked(MarkRules.PickToHunt(new HuntAnimals("hare"), firstHareMarked)));
        }

        [Fact]
        public void EveryOneOfTheKindAlreadyMarkedIsRefused()
        {
            WildAnimal[] allMarked = NearestTheColonyFirst.Select(animal => animal with { MarkedToHunt = true }).ToArray();

            Assert.Contains("already marked", Refusal(MarkRules.PickToHunt(new HuntAnimals("hare"), allMarked)));
        }

        [Fact]
        public void WithACellTheAnimalNearestThatCellIsPickedEvenAfterItWalkedSomeCells()
        {
            Assert.Equal(new[] { 2 }, Picked(MarkRules.PickToHunt(new HuntAnimals("hare", 1, new MapCell(85, 60)), NearestTheColonyFirst)));
        }

        [Fact]
        public void WithACellAndNoneOfTheKindNearItTheRefusalNamesTheNearestOne()
        {
            string refusal = Refusal(MarkRules.PickToHunt(new HuntAnimals("muffalo", 1, new MapCell(10, 200)), NearestTheColonyFirst));

            Assert.Contains("(10,200)", refusal);
            Assert.Contains(MarkRules.HuntSearchCells.ToString(), refusal);
            Assert.Contains("(60,50)", refusal);
        }

        [Fact]
        public void AnAnimalNotOnTheMapIsRefusedListingTheKindsThatCanBeHunted()
        {
            string refusal = Refusal(MarkRules.PickToHunt(new HuntAnimals("thrumbo"), NearestTheColonyFirst));

            Assert.Contains("thrumbo", refusal);
            Assert.Contains("hare", refusal);
            Assert.Contains("muffalo", refusal);
        }

        [Fact]
        public void NoWildAnimalAtAllIsRefused()
        {
            Assert.Contains("thrumbo", Refusal(MarkRules.PickToHunt(new HuntAnimals("thrumbo"), new WildAnimal[0])));
        }

        [Fact]
        public void TheMarkedTextNamesEachAnimalAndItsCell()
        {
            string done = MarkRules.HuntMarked(new[] { NearestTheColonyFirst[0], NearestTheColonyFirst[2] }, "", null);

            Assert.Contains("(52,50)", done);
            Assert.Contains("(70,50)", done);
            Assert.Contains("Hunting", done);
        }

        [Fact]
        public void AHunterWithHuntingWorkAndAGunMeansNoWarning()
        {
            var hunters = new[] { new Hunter("Anna", HuntingOn: true, CannotHunt: false, HasHuntingWeapon: true) };

            Assert.Null(MarkRules.WhyNobodyHunts(hunters));
        }

        [Fact]
        public void HuntersWithoutAGunWithAmmoAreNamedAndAnArmedColonistIsSuggested()
        {
            var hunters = new[]
            {
                new Hunter("Stanley", HuntingOn: true, CannotHunt: false, HasHuntingWeapon: false),
                new Hunter("Shad", HuntingOn: false, CannotHunt: false, HasHuntingWeapon: true),
                new Hunter("Anna", HuntingOn: false, CannotHunt: true, HasHuntingWeapon: true),
            };

            string? warning = MarkRules.WhyNobodyHunts(hunters);

            Assert.NotNull(warning);
            Assert.Contains("Stanley", warning);
            Assert.Contains("ammo", warning);
            Assert.Contains("Shad", warning);
            Assert.DoesNotContain("Anna", warning);
        }

        [Fact]
        public void NobodyWithHuntingWorkIsSaid()
        {
            var hunters = new[] { new Hunter("Shad", HuntingOn: false, CannotHunt: false, HasHuntingWeapon: true) };

            string? warning = MarkRules.WhyNobodyHunts(hunters);

            Assert.NotNull(warning);
            Assert.Contains("Hunting", warning);
            Assert.Contains("Shad", warning);
        }

        [Fact]
        public void TheWarningIsPartOfTheMarkedText()
        {
            string done = MarkRules.HuntMarked(new[] { NearestTheColonyFirst[0] }, "", "nobody can shoot");

            Assert.Contains("(52,50)", done);
            Assert.Contains("nobody can shoot", done);
        }
    }
}
