using System;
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
            var lockedTwin = new ResearchProject("electricity grid", 2000) { MissingPrerequisites = new[] { "electricity" } };
            var projects = new[] { new ResearchProject("electric smelting", 800) { MissingPrerequisites = new[] { "electricity" } }, lockedTwin, new ResearchProject("electric cremation", 500) };
            Assert.Equal("electric cremation", Assert.IsType<ResearchFound>(ResearchRules.Pick("electric", projects)).Project.Label);
        }

        [Fact]
        public void StartingNamesTheProjectAndWhatStillStopsResearch()
        {
            string ready = ResearchRules.Done(Electricity, Facts());
            Assert.Contains("electricity", ready);
            Assert.DoesNotContain("bench", ready);

            string stalled = ResearchRules.Done(Electricity, new ResearchFacts(Projects, false, Array.Empty<string>()));
            Assert.Contains("research bench", stalled);
            Assert.Contains("Research work", stalled);
        }

        [Fact]
        public void TheSectionShowsTheCurrentProjectWithProgress()
        {
            var current = new ResearchProject("electricity", 1200) { IsCurrent = true, PercentDone = 42 };
            string section = ResearchRules.Section(Facts(current, Stonecutting) with { DaysLeft = 2.6 });
            Assert.Contains("electricity", section);
            Assert.Contains("42%", section);
            Assert.Contains("3 days", section);
        }

        [Fact]
        public void TheSectionLeavesOutADayEstimateItDoesNotHave()
        {
            var current = new ResearchProject("electricity", 1200) { IsCurrent = true, PercentDone = 42 };
            Assert.DoesNotContain("day", ResearchRules.Section(Facts(current)));
        }

        [Fact]
        public void TheSectionSaysWhenThereIsNoCurrentProject()
        {
            string section = ResearchRules.Section(Facts());
            Assert.Contains("no current project", section);
        }

        [Fact]
        public void TheSectionListsOnlyProjectsThatCanStartWithCostAndBuildings()
        {
            string section = ResearchRules.Section(Facts());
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
        public void TheSectionNamesWhyResearchCannotHappen()
        {
            string noBench = ResearchRules.Section(new ResearchFacts(Projects, false, new[] { "Ana" }));
            Assert.Contains("research bench", noBench);
            Assert.Contains("Ana", noBench);

            string nobody = ResearchRules.Section(new ResearchFacts(Projects, true, Array.Empty<string>()));
            Assert.Contains("Research work", nobody);
            Assert.DoesNotContain("research bench", nobody);
        }

        [Fact]
        public void PaceGivesNoEstimateBeforeHalfADayOfWatching()
        {
            var pace = new ResearchPace();
            Assert.Null(pace.DaysLeft("electricity", 0.10, 0));
            Assert.Null(pace.DaysLeft("electricity", 0.15, 15000));
        }

        [Fact]
        public void PaceEstimatesFromProgressSinceItFirstSawTheProject()
        {
            var pace = new ResearchPace();
            pace.DaysLeft("electricity", 0.10, 0);
            double? days = pace.DaysLeft("electricity", 0.30, ResearchPace.TicksPerDay);
            Assert.NotNull(days);
            Assert.Equal(3.5, days!.Value, 3);
        }

        [Fact]
        public void PaceStartsOverWhenTheProjectChangesOrNothingMoves()
        {
            var pace = new ResearchPace();
            pace.DaysLeft("electricity", 0.10, 0);
            Assert.Null(pace.DaysLeft("stonecutting", 0.50, ResearchPace.TicksPerDay));
            Assert.Null(pace.DaysLeft("stonecutting", 0.50, ResearchPace.TicksPerDay * 2));
        }

        [Fact]
        public void TheOverseerMessageCarriesTheResearchSection()
        {
            var facts = new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 0, 0) { Research = Facts() };
            string message = OverseerText.UserMessage(facts, new OverseerMemory("", Array.Empty<DecisionNote>()));
            Assert.Contains("stonecutting 300", message);
        }

        [Fact]
        public void TheResearchToolNamesTheProject()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("research", @"{""project"":""microelectronics basics"",""thought"":""t""}"), ToolSets.Overseer, out ColonistAction? action, out string error), error);
            Assert.Equal(new StartResearch("microelectronics basics"), action);
            Assert.True(ActionText.TryParse("research microelectronics basics", out ColonistAction? fromLine, out string lineError), lineError);
            Assert.Equal(new StartResearch("microelectronics basics"), fromLine);
        }
    }
}
