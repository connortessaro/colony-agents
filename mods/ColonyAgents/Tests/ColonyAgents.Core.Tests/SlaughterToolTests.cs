using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class SlaughterToolTests
    {
        private static ColonyAnimal Muffalo(string name, int x) => new ColonyAnimal(name, "muffalo", x, 30) { Grazes = true, NeedsPen = true };

        private static readonly OtherAnimal WildBoomalope = new OtherAnimal("boomalope", 70, 70) { Wildness = 0.25f };

        private static ColonyAnimal[] Herd => new[]
        {
            Muffalo("Bessie", 40) with { Hauls = true },
            Muffalo("", 41) with { BondedTo = "Anna" },
            Muffalo("", 42),
            Muffalo("", 43) with { MarkedToSlaughter = true },
            new ColonyAnimal("Rex", "husky", 44, 30),
        };

        [Fact]
        public void AToolCallSlaughtersOneOrANumberOfAKind()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("slaughter", @"{""label"":""muffalo"",""count"":2}"), ToolSets.Overseer, out ColonistAction? two, out _));
            Assert.Equal(new SlaughterAnimals("muffalo", 2), two);
            Assert.True(ToolCallAction.TryMake(new ToolCall("slaughter", @"{""label"":""Bessie""}"), ToolSets.Overseer, out ColonistAction? one, out _));
            Assert.Equal(new SlaughterAnimals("Bessie", 1), one);
            Assert.False(ToolCallAction.TryMake(new ToolCall("slaughter", @"{""label"":""muffalo"",""count"":0}"), ToolSets.Overseer, out _, out _));
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameOrder()
        {
            Assert.True(ActionText.TryParse("slaughter muffalo 2", out ColonistAction? two, out _));
            Assert.Equal(new SlaughterAnimals("muffalo", 2), two);
            Assert.True(ActionText.TryParse("slaughter Bessie", out ColonistAction? one, out _));
            Assert.Equal(new SlaughterAnimals("Bessie", 1), one);
            Assert.True(ActionText.TryParse(two.Line, out ColonistAction? again, out _));
            Assert.Equal(two, again);
        }

        [Fact]
        public void ANamedAnimalIsTheOnePicked()
        {
            AnimalPick pick = AnimalRules.PickToSlaughter("Bessie", 3, Herd, Array.Empty<OtherAnimal>());

            Assert.Equal(new[] { 0 }, ((AnimalsPicked)pick).Indexes);
        }

        [Fact]
        public void ByKindTheUntrainedUnbondedAndUnmarkedArePickedFirstAndTheBondedOneIsNamedAsSkipped()
        {
            AnimalPick pick = AnimalRules.PickToSlaughter("muffalo", 3, Herd, Array.Empty<OtherAnimal>());

            var picked = (AnimalsPicked)pick;
            Assert.Equal(new[] { 2, 0 }, picked.Indexes);
            Assert.Contains("Anna", picked.Note);
            Assert.Contains("2", picked.Note);
        }

        [Fact]
        public void WhenEveryOneLeftIsBondedTheOrderIsRefusedNamingWhoTheyAreBondedTo()
        {
            ColonyAnimal[] bonded = { Muffalo("Daisy", 40) with { BondedTo = "Anna" } };

            AnimalPick pick = AnimalRules.PickToSlaughter("muffalo", 1, bonded, Array.Empty<OtherAnimal>());

            string refusal = ((NoAnimalPicked)pick).Refusal;
            Assert.Contains("Daisy", refusal);
            Assert.Contains("Anna", refusal);
        }

        [Fact]
        public void AnAnimalThatIsNotTheColonysIsRefused()
        {
            AnimalPick wild = AnimalRules.PickToSlaughter("boomalope", 1, Herd, new[] { WildBoomalope });
            AnimalPick missing = AnimalRules.PickToSlaughter("alpaca", 1, Herd, new[] { WildBoomalope });
            AnimalPick allMarked = AnimalRules.PickToSlaughter("muffalo", 1, new[] { Muffalo("", 43) with { MarkedToSlaughter = true } }, Array.Empty<OtherAnimal>());

            string wildRefusal = ((NoAnimalPicked)wild).Refusal;
            Assert.Contains("colony", wildRefusal);
            Assert.Contains("hunt", wildRefusal);
            string missingRefusal = ((NoAnimalPicked)missing).Refusal;
            Assert.Contains("alpaca", missingRefusal);
            Assert.Contains("muffalo", missingRefusal);
            Assert.Contains("husky", missingRefusal);
            Assert.Contains("already", ((NoAnimalPicked)allMarked).Refusal);
        }

        [Fact]
        public void SlaughterNeedsAColonistOnHandlingWork()
        {
            string? refusal = AnimalRules.WhyNoHandler(new[] { new Handler("Bob", 3) });

            Assert.Contains("Handling", refusal);
            Assert.Contains("Bob", refusal);
            Assert.Null(AnimalRules.WhyNoHandler(new[] { new Handler("Bob", 3) { HandlingOn = true } }));
        }

        [Fact]
        public void TheMarkedAnimalsAreNamedWithTheirCells()
        {
            Done done = AnimalRules.MarkedToSlaughter(new[] { Herd[2], Herd[0] }, "skipped one");

            Assert.Contains("(42,30)", done.Description);
            Assert.Contains("Bessie", done.Description);
            Assert.Contains("skipped one", done.Description);
            Assert.Contains("Handling", done.Description);
        }
    }
}
