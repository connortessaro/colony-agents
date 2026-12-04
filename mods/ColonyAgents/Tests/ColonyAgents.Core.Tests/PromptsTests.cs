using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PromptsTests
    {
        private static readonly MindMemory NothingRemembered = new MindMemory("", "", Array.Empty<string>(), Array.Empty<DecisionNote>());

        private static string[] FilledLines(string message)
        {
            return message.Split('\n').Where(line => line.Trim().Length > 0).ToArray();
        }

        [Fact]
        public void PerceptionComesFirstThenAboutMePlanThoughtsAndDecisionsInThatOrder()
        {
            var memory = new MindMemory(
                "ABOUT-ME-TEXT",
                "PLAN-TEXT",
                new[] { "THOUGHT-ONE", "THOUGHT-TWO" },
                new[] { new DecisionNote("DECISION-ACTION", "DECISION-RESULT") });

            string message = Prompts.UserMessage("PERCEPTION", memory);

            string[] inOrder = { "PERCEPTION", "ABOUT-ME-TEXT", "PLAN-TEXT", "THOUGHT-ONE", "THOUGHT-TWO", "DECISION-ACTION" };
            int[] places = inOrder.Select(text => message.IndexOf(text, StringComparison.Ordinal)).ToArray();
            Assert.All(places, place => Assert.True(place >= 0));
            Assert.Equal(places.OrderBy(place => place).ToArray(), places);
        }

        [Fact]
        public void AnEmptyMemoryAddsOnlyTheNothingDecidedLine()
        {
            string[] lines = FilledLines(Prompts.UserMessage("PERCEPTION", NothingRemembered));

            Assert.Equal(3, lines.Length);
            Assert.Equal("PERCEPTION", lines[0]);
        }

        [Fact]
        public void EachFilledSectionAddsOneHeadingAndItsLines()
        {
            int empty = FilledLines(Prompts.UserMessage("PERCEPTION", NothingRemembered)).Length;

            Assert.Equal(empty + 2, FilledLines(Prompts.UserMessage("PERCEPTION", NothingRemembered with { AboutMe = "I am a cook." })).Length);
            Assert.Equal(empty + 3, FilledLines(Prompts.UserMessage("PERCEPTION", NothingRemembered with { PlanNote = "chop 3 trees\nthen build a campfire" })).Length);
            Assert.Equal(empty + 3, FilledLines(Prompts.UserMessage("PERCEPTION", NothingRemembered with { Thoughts = new[] { "I am cold.", "I am hungry." } })).Length);
        }

        [Fact]
        public void EachDecisionShowsItsActionResultAndOutcomeOnOneLine()
        {
            var memory = NothingRemembered with
            {
                Decisions = new[]
                {
                    new DecisionNote("goto 62 94", "Done: walking to (62,94)", "finished"),
                    new DecisionNote("eat", "Refused: you are not hungry: Food 91%"),
                },
            };

            string[] lines = Prompts.UserMessage("PERCEPTION", memory).Split('\n');

            Assert.Single(lines, line => line.Contains("goto 62 94") && line.Contains("Done: walking to (62,94)") && line.Contains("finished"));
            Assert.Single(lines, line => line.Contains("eat") && line.Contains("Refused: you are not hungry: Food 91%"));
            Assert.True(Array.FindIndex(lines, line => line.Contains("goto 62 94")) < Array.FindIndex(lines, line => line.Contains("Refused")));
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
