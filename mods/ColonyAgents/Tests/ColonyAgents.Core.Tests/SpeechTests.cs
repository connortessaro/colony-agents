using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class SpeechTests
    {
        private static readonly SpeechFacts CloseColonist = new SpeechFacts(SameMap: true, HearerIsFreeColonist: true, HearerIsSpeaker: false, CellsAway: 5f);

        [Fact]
        public void AFreeColonistOnTheSameMapWithinTwentyCellsCanBeSpokenTo()
        {
            Assert.Null(SpeechRules.Refusal("Anna", CloseColonist));
            Assert.Null(SpeechRules.Refusal("Anna", CloseColonist with { CellsAway = 20f }));
        }

        [Fact]
        public void SpeechIsRefusedForAHearerOnAnotherMapNotAFreeColonistTheSpeakerOrTooFar()
        {
            Assert.NotNull(SpeechRules.Refusal("Anna", CloseColonist with { SameMap = false }));
            Assert.NotNull(SpeechRules.Refusal("Anna", CloseColonist with { HearerIsFreeColonist = false }));
            Assert.NotNull(SpeechRules.Refusal("Anna", CloseColonist with { HearerIsSpeaker = true }));
            Assert.NotNull(SpeechRules.Refusal("Anna", CloseColonist with { CellsAway = 20.5f }));
        }

        [Fact]
        public void AHearerOnAnotherMapIsRefusedForThatEvenWhenFarAway()
        {
            Assert.Equal(
                SpeechRules.Refusal("Anna", CloseColonist with { SameMap = false }),
                SpeechRules.Refusal("Anna", CloseColonist with { SameMap = false, CellsAway = 300f }));
        }

        [Fact]
        public void SpokenTextIsCleanedAndCappedAtTwoHundredCharacters()
        {
            Assert.Equal(200, SpeechRules.Cut(new string('a', 500)).Length);
            Assert.Equal("let us build a fire", SpeechRules.Cut("  let us build a fire \u0001 "));
        }

        [Fact]
        public void AHearerKeepsAtMostThreeWordsAndDropsTheOldest()
        {
            var heard = new HeardWords();
            heard.Add("Anna", "one");
            heard.Add("Shad", "two");
            heard.Add("Anna", "three");
            heard.Add("Stanley", "four");

            Assert.Equal(3, heard.Count);
            Assert.Equal(new[] { "two", "three", "four" }, heard.TakeAll().Select(word => word.Text).ToArray());
        }

        [Fact]
        public void AHearerDropsARepeatOfTheSameTextFromTheSameSpeaker()
        {
            var heard = new HeardWords();
            heard.Add("Shad", "build beds");
            heard.Add("Shad", "build beds");
            heard.Add("Anna", "build beds");

            Assert.Equal(2, heard.Count);
        }

        [Fact]
        public void TakingTheHeardWordsEmptiesTheQueue()
        {
            var heard = new HeardWords();
            heard.Add("Anna", "chop the oak");

            var taken = heard.TakeAll();

            Assert.Equal(new HeardWord("Anna", "chop the oak"), Assert.Single(taken));
            Assert.Equal(0, heard.Count);
            Assert.Empty(heard.TakeAll());
        }

        [Fact]
        public void HeardTextIsCappedWhenItIsAdded()
        {
            var heard = new HeardWords();
            heard.Add("Anna", new string('b', 400));

            Assert.Equal(SpeechRules.MostCharacters, heard.TakeAll()[0].Text.Length);
        }

        [Fact]
        public void EmptyHeardTextIsNotKept()
        {
            var heard = new HeardWords();
            heard.Add("Anna", "   ");

            Assert.Equal(0, heard.Count);
        }
    }
}
