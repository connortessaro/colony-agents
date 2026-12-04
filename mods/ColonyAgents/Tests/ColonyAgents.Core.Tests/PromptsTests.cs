using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PromptsTests
    {
        [Fact]
        public void FirstMessageSaysNothingWasDecidedYet()
        {
            string message = Prompts.UserMessage("PERCEPTION\n", Array.Empty<DecisionNote>());

            Assert.Equal("PERCEPTION\n\nYou have not decided anything yet.\n\nChoose one action now by calling a tool.", message);
        }

        [Fact]
        public void RecentDecisionsAreListedOldestFirstWithTheirResults()
        {
            string message = Prompts.UserMessage("PERCEPTION", new[]
            {
                new DecisionNote("goto 62 94", "Done: walking to (62,94)"),
                new DecisionNote("eat", "Refused: you are not hungry: Food 91%"),
            });

            Assert.Equal(
                "PERCEPTION\n\nYour last decisions, oldest first:\n  goto 62 94: Done: walking to (62,94)\n  eat: Refused: you are not hungry: Food 91%\n\nChoose one action now by calling a tool.",
                message);
        }

        [Fact]
        public void ADecisionWithAnOutcomeShowsItAfterTheResult()
        {
            string message = Prompts.UserMessage("PERCEPTION", new[]
            {
                new DecisionNote("goto 62 94", "Done: walking to (62,94)", "finished"),
                new DecisionNote("eat", "Done: eating simple meal", JobEnding.StillRunning),
            });

            Assert.Equal(
                "PERCEPTION\n\nYour last decisions, oldest first:\n  goto 62 94: Done: walking to (62,94). Outcome: finished\n  eat: Done: eating simple meal. Outcome: still running\n\nChoose one action now by calling a tool.",
                message);
        }

        [Fact]
        public void ThePlanNoteHasItsOwnHeadingBeforeTheDecisions()
        {
            string message = Prompts.UserMessage("PERCEPTION", new[] { new DecisionNote("note", "Done: saved your plan note") }, "chop 3 trees\nthen build a campfire");

            Assert.Equal(
                "PERCEPTION\n\nYour plan note:\nchop 3 trees\nthen build a campfire\n\nYour last decisions, oldest first:\n  note: Done: saved your plan note\n\nChoose one action now by calling a tool.",
                message);
        }

        [Fact]
        public void AnEmptyPlanNoteAddsNothing()
        {
            Assert.Equal(
                Prompts.UserMessage("PERCEPTION", Array.Empty<DecisionNote>()),
                Prompts.UserMessage("PERCEPTION", Array.Empty<DecisionNote>(), ""));
        }

        [Fact]
        public void SystemPromptNamesNoPeopleOrProjects()
        {
            Assert.DoesNotContain("Connor", Prompts.ColonistSystem);
            Assert.DoesNotContain("rimworld-colony", Prompts.ColonistSystem);
            Assert.DoesNotContain("rimworld-mods", Prompts.ColonistSystem);
            Assert.Contains("keep_going", Prompts.ColonistSystem);
        }
    }
}
