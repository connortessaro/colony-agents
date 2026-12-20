using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PawnPromptTests
    {
        private static readonly MindMemory NothingRemembered = new MindMemory("", "", Array.Empty<string>(), Array.Empty<RememberedFailure>(), Array.Empty<DecisionNote>());

        private static string[] FilledLines(string message)
        {
            return message.Split('\n').Where(line => line.Trim().Length > 0).ToArray();
        }

        [Fact]
        public void PerceptionComesFirstThenAboutMePlanThoughtsFailuresAndDecisionsInThatOrder()
        {
            var memory = new MindMemory(
                "ABOUT-ME-TEXT",
                "PLAN-TEXT",
                new[] { "THOUGHT-ONE", "THOUGHT-TWO" },
                new[] { new RememberedFailure("FAILED-ACTION", "FAILED-REASON", 2, 100) },
                new[] { new DecisionNote("DECISION-ACTION", new Done("DECISION-RESULT")) });

            string message = PawnPrompt.UserMessage("PERCEPTION", memory);

            string[] inOrder = { "PERCEPTION", "ABOUT-ME-TEXT", "PLAN-TEXT", "THOUGHT-ONE", "THOUGHT-TWO", "FAILED-REASON", "DECISION-ACTION" };
            int[] places = inOrder.Select(text => message.IndexOf(text, StringComparison.Ordinal)).ToArray();
            Assert.All(places, place => Assert.True(place >= 0));
            Assert.Equal(places.OrderBy(place => place).ToArray(), places);
        }

        [Fact]
        public void AnEmptyMemoryAddsOnlyTheNothingDecidedLine()
        {
            string[] lines = FilledLines(PawnPrompt.UserMessage("PERCEPTION", NothingRemembered));

            Assert.Equal(3, lines.Length);
            Assert.Equal("PERCEPTION", lines[0]);
        }

        [Fact]
        public void EachFilledSectionAddsOneHeadingAndItsLines()
        {
            int empty = FilledLines(PawnPrompt.UserMessage("PERCEPTION", NothingRemembered)).Length;

            Assert.Equal(empty + 2, FilledLines(PawnPrompt.UserMessage("PERCEPTION", NothingRemembered with { AboutMe = "I am a cook." })).Length);
            Assert.Equal(empty + 3, FilledLines(PawnPrompt.UserMessage("PERCEPTION", NothingRemembered with { PlanNote = "chop 3 trees\nthen build a campfire" })).Length);
            Assert.Equal(empty + 3, FilledLines(PawnPrompt.UserMessage("PERCEPTION", NothingRemembered with { Thoughts = new[] { "I am cold.", "I am hungry." } })).Length);
            Assert.Equal(empty + 2, FilledLines(PawnPrompt.UserMessage("PERCEPTION", NothingRemembered with { Failures = new[] { new RememberedFailure("eat", "there is no food you can reach", 9, 100) } })).Length);
        }

        [Fact]
        public void APlayerOrderShowsWhatWasOrderedAndHowItEnded()
        {
            var memory = NothingRemembered with { PlayerOrders = new[] { new PlayerOrderNote(7, "equipping knife at (52,60)", "finished") } };

            string message = PawnPrompt.UserMessage("PERCEPTION", memory);

            Assert.Contains("  equipping knife at (52,60): finished\n", message);
            Assert.True(message.IndexOf("What the player ordered me", StringComparison.Ordinal) < message.IndexOf("I have not decided anything yet", StringComparison.Ordinal));
        }

        [Fact]
        public void TheSystemPromptNamesTheSectionThatListsPlayerOrders()
        {
            string section = FilledLines(PawnPrompt.UserMessage("PERCEPTION", NothingRemembered with { PlayerOrders = new[] { new PlayerOrderNote(7, "equipping knife", "finished") } }))[1];

            Assert.Contains(section.Split(',')[0], PawnPrompt.ColonistSystem);
        }

        [Fact]
        public void EachDecisionShowsItsActionResultAndOutcomeOnOneLine()
        {
            var memory = NothingRemembered with
            {
                Decisions = new[]
                {
                    new DecisionNote("goto 62 94", new Done("walking to (62,94)"), "finished"),
                    new DecisionNote("eat", new Refused("you are not hungry: Food 91%")),
                },
            };

            string[] lines = PawnPrompt.UserMessage("PERCEPTION", memory).Split('\n');

            Assert.Single(lines, line => line.Contains("goto 62 94") && line.Contains("Done: walking to (62,94)") && line.Contains("finished"));
            Assert.Single(lines, line => line.Contains("eat") && line.Contains("Refused: you are not hungry: Food 91%"));
            Assert.True(Array.FindIndex(lines, line => line.Contains("goto 62 94")) < Array.FindIndex(lines, line => line.Contains("Refused")));
        }

        [Fact]
        public void ARefusalShowsItsActionCountAndReasonOnOneLine()
        {
            var memory = NothingRemembered with { Failures = new[] { new RememberedFailure("eat", "there is no food you can reach", 9, 100) } };

            string[] lines = PawnPrompt.UserMessage("PERCEPTION", memory).Split('\n');

            Assert.Single(lines, line => line.Contains("eat") && line.Contains("9") && line.Contains("there is no food you can reach"));
        }

        [Fact]
        public void ACollapsedDecisionShowsHowManyTimesItWasMade()
        {
            var memory = NothingRemembered with { Decisions = new[] { new DecisionNote("keep going", new Done("you keep doing what you were doing"), "", 3) } };

            string once = PawnPrompt.UserMessage("PERCEPTION", NothingRemembered with { Decisions = new[] { new DecisionNote("keep going", new Done("you keep doing what you were doing")) } });
            string threeTimes = PawnPrompt.UserMessage("PERCEPTION", memory);

            Assert.DoesNotContain("3", once);
            Assert.Single(threeTimes.Split('\n'), line => line.Contains("keep going") && line.Contains("3"));
        }

        [Fact]
        public void HeardWordsShowOnePerLineWithTheSpeakerAfterTheDecisions()
        {
            var memory = NothingRemembered with
            {
                Decisions = new[] { new DecisionNote("DECISION-ACTION", new Done("DECISION-RESULT")) },
                Heard = new[] { new HeardWord("Anna", "FIRST-WORDS"), new HeardWord("Shad", "SECOND-WORDS") },
            };

            string[] lines = PawnPrompt.UserMessage("PERCEPTION", memory).Split('\n');

            int decision = Array.FindIndex(lines, line => line.Contains("DECISION-ACTION"));
            int first = Array.FindIndex(lines, line => line.Contains("Anna") && line.Contains("FIRST-WORDS"));
            int second = Array.FindIndex(lines, line => line.Contains("Shad") && line.Contains("SECOND-WORDS"));
            Assert.True(decision >= 0 && first > decision && second > first);
            Assert.True(second < Array.FindIndex(lines, line => line.StartsWith("Choose one action")));
        }

        [Fact]
        public void HeardWordsAddOneLineEach()
        {
            int empty = FilledLines(PawnPrompt.UserMessage("PERCEPTION", NothingRemembered)).Length;

            Assert.Equal(empty + 2, FilledLines(PawnPrompt.UserMessage("PERCEPTION", NothingRemembered with { Heard = new[] { new HeardWord("Anna", "hi"), new HeardWord("Shad", "ho") } })).Length);
        }

        [Fact]
        public void SystemPromptSaysWhatTheRidersAreAndThatOnlyKeepGoingTakesAboutMe()
        {
            Assert.Contains("thought", PawnPrompt.ColonistSystem);
            Assert.Contains(PlanNote.MostCharacters + " characters", PawnPrompt.ColonistSystem);

            string[] sentences = PawnPrompt.ColonistSystem.Split('.');
            string aboutMe = Assert.Single(sentences, sentence => sentence.Contains("about_me"));

            Assert.Contains(IdentityText.MostCharacters + " characters", aboutMe);
            Assert.Contains("keep_going", aboutMe);
        }

        [Fact]
        public void SystemPromptSaysTheColonistLivesWhileTheRoutineFollowsWorkPriorities()
        {
            Assert.Contains("work priorities", PawnPrompt.ColonistSystem);
            Assert.DoesNotContain("overseer", PawnPrompt.ColonistSystem);
            foreach (string part in new[] { "eat", "rest", "talk with the others", "danger", "say what I want" })
                Assert.Contains(part, PawnPrompt.ColonistSystem);
        }

        [Fact]
        public void SystemPromptNamesNoPeopleOrProjects()
        {
            Assert.DoesNotContain("Connor", PawnPrompt.ColonistSystem);
            Assert.DoesNotContain("rimworld-colony", PawnPrompt.ColonistSystem);
            Assert.DoesNotContain("rimworld-mods", PawnPrompt.ColonistSystem);
            Assert.Contains("keep_going", PawnPrompt.ColonistSystem);
        }
    }
}
