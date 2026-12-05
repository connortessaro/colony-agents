using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ReleaseAnimalToolTests
    {
        private static ColonyAnimal[] Animals => new[]
        {
            new ColonyAnimal("Rex", "husky", 44, 30) { BondedTo = "Anna" },
            new ColonyAnimal("", "muffalo", 40, 30) { MarkedToRelease = true },
            new ColonyAnimal("", "muffalo", 41, 30),
            new ColonyAnimal("", "megasloth", 42, 30) { CanBeReleased = false },
        };

        [Fact]
        public void AToolCallReleasesOneAnimalByNameOrKind()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("release_animal", @"{""label"":""Rex""}"), ToolSets.Overseer, out ColonistAction? action, out _));
            Assert.Equal(new ReleaseAnimal("Rex"), action);
            Assert.True(ActionText.TryParse("release_animal Rex", out ColonistAction? typed, out _));
            Assert.Equal(action, typed);
            Assert.True(ActionText.TryParse(typed.Line, out ColonistAction? again, out _));
            Assert.Equal(typed, again);
        }

        [Fact]
        public void TheNamedAnimalOrTheFirstOfTheKindNotYetMarkedIsPicked()
        {
            Assert.Equal(new[] { 0 }, ((AnimalsPicked)AnimalRules.PickToRelease("rex", Animals, Array.Empty<OtherAnimal>())).Indexes);
            Assert.Equal(new[] { 2 }, ((AnimalsPicked)AnimalRules.PickToRelease("muffalo", Animals, Array.Empty<OtherAnimal>())).Indexes);
        }

        [Fact]
        public void AnAnimalThatCannotGoIsRefusedWithTheCause()
        {
            string wild = ((NoAnimalPicked)AnimalRules.PickToRelease("boomalope", Animals, new[] { new OtherAnimal("boomalope", 70, 70) })).Refusal;
            string cannot = ((NoAnimalPicked)AnimalRules.PickToRelease("megasloth", Animals, Array.Empty<OtherAnimal>())).Refusal;
            string marked = ((NoAnimalPicked)AnimalRules.PickToRelease("muffalo", new[] { Animals[1] }, Array.Empty<OtherAnimal>())).Refusal;

            Assert.Contains("colony", wild);
            Assert.Contains("megasloth", cannot);
            Assert.Contains("already", marked);
        }

        [Fact]
        public void TheResultNamesTheAnimalAndWhoItIsBondedTo()
        {
            Done done = AnimalRules.MarkedToRelease(Animals[0]);

            Assert.Contains("Rex", done.Description);
            Assert.Contains("(44,30)", done.Description);
            Assert.Contains("Anna", done.Description);
        }
    }
}
