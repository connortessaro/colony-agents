using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ResearchTests
    {
        private static readonly ResearchProject Electricity = new ResearchProject("electricity", 1200)
        {
            UnlocksBuildings = new[] { "power conduit", "wood-fired generator", "battery", "power switch", "wall lamp", "standing lamp" },
        };

        private static readonly ResearchProject Stonecutting = new ResearchProject("stonecutting", 300);

        private static readonly ResearchProject Pemmican = new ResearchProject("pemmican", 200) { Finished = true, PercentDone = 100 };

        private static readonly ResearchProject Batteries = new ResearchProject("battery upgrades", 900)
        {
            MissingPrerequisites = new[] { "electricity", "smithing" },
        };

        private static readonly ResearchProject Multianalyzer = new ResearchProject("multi-analyzer", 3000)
        {
            MissingBench = new[] { "hi-tech research bench" },
        };

        private static readonly ResearchProject Shields = new ResearchProject("shield belts", 4000)
        {
            OtherLocks = new[] { "Insufficient techprints applied (0 / 2)" },
        };

        private static readonly ResearchProject[] Projects = { Electricity, Stonecutting, Pemmican, Batteries, Multianalyzer, Shields };

        private static ResearchFacts Facts(params ResearchProject[] projects)
        {
            return new ResearchFacts(projects.Length == 0 ? Projects : projects, true, new[] { "Ana" });
        }

        private static string Refusal(string asked)
        {
            return Assert.IsType<ResearchRefused>(ResearchRules.Pick(asked, Projects)).Reason;
        }

        private static List<string> Section(ResearchFacts research)
        {
            var facts = new ColonistFacts("Ann", 31, 120, 130, "hauling wood", new NeedReading[0])
            {
                Research = research,
                Colony = new ColonyFacts { Date = "5th of Aprimay, 5500", Hour = 14, Season = "spring" },
            };
            List<string> lines = PerceptionText.Format(facts).Split('\n').Select(line => line.TrimEnd('\r')).ToList();
            int start = lines.IndexOf(ResearchRules.Heading);
            Assert.True(start >= 0, "the prompt has no research section");
            int end = lines.FindIndex(start, line => line.StartsWith("Time:"));
            return lines.GetRange(start, end - start);
        }

        private static string Text(ResearchFacts research)
        {
            return string.Join("\n", Section(research));
        }

        [Fact]
        public void AProjectIsFoundByItsLabelInAnySpelling()
        {
            Assert.Equal(Electricity, Assert.IsType<ResearchFound>(ResearchRules.Pick("Electricity", Projects)).Project);
            Assert.Equal(Stonecutting, Assert.IsType<ResearchFound>(ResearchRules.Pick("stone_cutting", Projects)).Project);
        }

        [Fact]
        public void AnUnknownProjectNamesTheClosest()
        {
            string refusal = Refusal("electricty");
            Assert.Contains("electricty", refusal);
            Assert.Contains("electricity", refusal);
        }

        [Fact]
        public void AFinishedProjectIsRefused()
        {
            string refusal = Refusal("pemmican");
            Assert.Contains("pemmican", refusal);
            Assert.Contains("finished", refusal);
        }

        [Fact]
        public void MissingPrerequisitesAreNamed()
        {
            string refusal = Refusal("battery upgrades");
            Assert.Contains("research first", refusal);
            Assert.Contains("electricity", refusal);
            Assert.Contains("smithing", refusal);
        }

        [Fact]
        public void AMissingBenchIsNamed()
        {
            Assert.Contains("hi-tech research bench", Refusal("multi-analyzer"));
        }

        [Fact]
        public void TheGamesOwnLockReasonIsPassedOn()
        {
            Assert.Contains("techprints applied (0 / 2)", Refusal("shield belts"));
        }

        [Fact]
        public void SeveralMatchesPreferTheOneThatCanStart()
        {
            var projects = new[]
            {
                new ResearchProject("electric smelting", 800) { MissingPrerequisites = new[] { "electricity" } },
                new ResearchProject("electricity grid", 2000) { MissingPrerequisites = new[] { "electricity" } },
                new ResearchProject("electric cremation", 500),
            };
            Assert.Equal("electric cremation", Assert.IsType<ResearchFound>(ResearchRules.Pick("electric", projects)).Project.Label);
        }

        [Fact]
        public void StartingNamesTheProjectAndWhatStillStopsResearch()
        {
            string ready = ResearchRules.Started(Electricity, Facts());
            Assert.Contains("electricity", ready);
            Assert.DoesNotContain("bench", ready);

            string stalled = ResearchRules.Started(Electricity, new ResearchFacts(Projects, false, Array.Empty<string>()));
            Assert.Contains("research bench", stalled);
            Assert.Contains("Research work", stalled);
        }

        [Fact]
        public void TheSectionShowsTheCurrentProjectWithProgress()
        {
            var current = new ResearchProject("electricity", 1200) { IsCurrent = true, PercentDone = 42 };
            string section = Text(Facts(current, Stonecutting));
            Assert.Contains("Current project: electricity, 42% of 1200", section);
        }

        [Fact]
        public void TheSectionSaysWhenThereIsNoCurrentProjectAndHowToStartOne()
        {
            string section = Text(Facts());
            Assert.Contains("no current project", section);
            Assert.Contains("start_research", section);
        }

        [Fact]
        public void TheSectionListsOnlyProjectsThatCanStartWithCostAndBuildings()
        {
            string section = Text(Facts());
            Assert.Contains("electricity 1200", section);
            Assert.Contains("stonecutting 300", section);
            Assert.Contains("wood-fired generator", section);
            Assert.Contains("2 more", section);
            Assert.DoesNotContain("standing lamp", section);
            Assert.DoesNotContain("pemmican", section);
            Assert.DoesNotContain("battery upgrades", section);
            Assert.DoesNotContain("multi-analyzer", section);
            Assert.DoesNotContain("shield belts", section);
        }

        [Fact]
        public void TheSectionListsTheCheapestProjectsFirstAndCountsTheRest()
        {
            ResearchProject[] open = Enumerable.Range(1, ResearchRules.MostProjectsShown + 4).Select(step => new ResearchProject("project " + step, 100 * step)).Reverse().ToArray();

            List<string> section = Section(Facts(open));

            Assert.Contains(section, line => line.Trim() == "project 1 100");
            Assert.DoesNotContain(section, line => line.Trim().StartsWith("project " + (ResearchRules.MostProjectsShown + 1) + " "));
            Assert.Contains(section, line => line.Trim() == "and 4 more");
        }

        [Fact]
        public void TheSectionNamesWhyResearchCannotHappen()
        {
            string noBench = Text(new ResearchFacts(Projects, false, new[] { "Ana" }));
            Assert.Contains("research bench", noBench);
            Assert.Contains("Ana", noBench);

            string nobody = Text(new ResearchFacts(Projects, true, Array.Empty<string>()));
            Assert.Contains("Research work", nobody);
            Assert.DoesNotContain("research bench", nobody);
        }

        [Fact]
        public void APromptWithoutResearchFactsHasNoResearchSection()
        {
            var facts = new ColonistFacts("Ann", 31, 120, 130, "hauling wood", new NeedReading[0]);
            Assert.DoesNotContain(ResearchRules.Heading, PerceptionText.Format(facts));
        }

        [Fact]
        public void TheSectionStaysSmallWhateverTheProjectsAre()
        {
            string longLabel = new string('R', 100);
            ResearchProject[] projects = Enumerable.Range(0, 200)
                .Select(step => new ResearchProject(longLabel + step, 99999) { UnlocksBuildings = Enumerable.Range(0, 20).Select(building => longLabel + building).ToArray() })
                .Append(new ResearchProject(longLabel, 99999) { IsCurrent = true, PercentDone = 99 })
                .ToArray();
            var research = new ResearchFacts(projects, false, Enumerable.Range(0, 20).Select(step => "Colonist" + step).ToArray());

            const int mostCharacters = 1800;
            int characters = Text(research).Length;

            Assert.True(characters <= mostCharacters, characters + " characters");
        }

        [Fact]
        public void TheToolAndTheLineNameTheProject()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("start_research", @"{""project"":""microelectronics basics"",""thought"":""t""}"), ToolSets.Pawn, out ColonistAction? action, out string error), error);
            Assert.Equal(new StartResearch("microelectronics basics"), action);
            Assert.True(ActionText.TryParse("start_research microelectronics basics", out ColonistAction? fromLine, out string lineError), lineError);
            Assert.Equal(new StartResearch("microelectronics basics"), fromLine);
        }

        [Fact]
        public void TheToolNeedsAProject()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("start_research", "{}"), ToolSets.Pawn, out _, out string error));
            Assert.Contains("project", error);
        }
    }
}
