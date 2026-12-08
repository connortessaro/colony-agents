using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class IdentityTextTests
    {
        private static readonly StoryLine Childhood = new StoryLine("Urbworld child", "Tynan grew up in a vast city. He learned to steal before he could read.");
        private static readonly StoryLine Adulthood = new StoryLine("Fashion designer", "Tynan made clothes for the rich.");
        private static readonly StoryLine Brawler = new StoryLine("Brawler", "Tynan likes to fight up close. He hates carrying a ranged weapon.");
        private static readonly StoryLine Nudist = new StoryLine("Nudist", "Tynan enjoys the feeling of freedom that comes from being nude.");

        [Fact]
        public void TheSeedNamesEveryBackstoryAndTraitWithTheFirstSentenceOfItsDescription()
        {
            string seed = IdentityText.Seed(new[] { Childhood, Adulthood }, new[] { Brawler, Nudist });

            Assert.Contains("Urbworld child", seed);
            Assert.Contains("Fashion designer", seed);
            Assert.Contains("Brawler", seed);
            Assert.Contains("Nudist", seed);
            Assert.Contains("Tynan grew up in a vast city.", seed);
            Assert.Contains("Tynan made clothes for the rich.", seed);
            Assert.Contains("Tynan likes to fight up close.", seed);
            Assert.Contains("Tynan enjoys the feeling of freedom that comes from being nude.", seed);
            Assert.DoesNotContain("He learned to steal", seed);
            Assert.DoesNotContain("He hates carrying", seed);
        }

        [Fact]
        public void TheSeedIsCutTo400CharactersButKeepsEveryTitleAndTrait()
        {
            var longChildhood = new StoryLine("Urbworld child", new string('a', 1000));
            var longTrait = new StoryLine("Brawler", new string('b', 1000));

            string seed = IdentityText.Seed(new[] { longChildhood, Adulthood }, new[] { longTrait, Nudist });

            Assert.Equal(IdentityText.MostCharacters, seed.Length);
            Assert.Contains("Urbworld child", seed);
            Assert.Contains("Fashion designer", seed);
            Assert.Contains("Brawler", seed);
            Assert.Contains("Nudist", seed);
        }

        [Fact]
        public void NoBackstoryAndNoTraitsGiveAnEmptySeed()
        {
            Assert.Equal("", IdentityText.Seed(Array.Empty<StoryLine>(), Array.Empty<StoryLine>()));
        }

        [Fact]
        public void AnEmptyDescriptionAddsOnlyItsTitle()
        {
            string withDescription = IdentityText.Seed(new[] { Adulthood }, Array.Empty<StoryLine>());
            string withoutDescription = IdentityText.Seed(new[] { Adulthood with { Description = "" } }, Array.Empty<StoryLine>());

            Assert.Contains("Fashion designer", withoutDescription);
            Assert.DoesNotContain("made clothes", withoutDescription);
            Assert.True(withoutDescription.Length < withDescription.Length);
        }

        [Fact]
        public void TheSeedDropsCharactersTheSaveFileCannotHold()
        {
            string seed = IdentityText.Seed(new[] { new StoryLine("Cook\u0001", "Tynan\u0002 cooked.") }, Array.Empty<StoryLine>());

            Assert.Contains("Cook", seed);
            Assert.Contains("Tynan cooked.", seed);
            Assert.False(seed.Contains('\u0001'));
            Assert.False(seed.Contains('\u0002'));
        }
    }
}
