using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class SharedProjectsTests
    {
        private const int Ann = 1;
        private const int Bo = 2;
        private const int Cal = 3;

        private static PlacedProject Placed(int placerId, string action, int tick)
        {
            string placer = placerId == Ann ? "Ann" : placerId == Bo ? "Bo" : "Cal";
            return new PlacedProject(placerId, placer, action, tick);
        }

        [Fact]
        public void AColonistSeesTheProjectsOthersPlacedNewestFirstWithWhoAndWhen()
        {
            var projects = new SharedProjects();
            projects.Add(Placed(Bo, "build_room 108 124 3 3", 1000));
            projects.Add(Placed(Ann, "place_zone growing 104 135 111 142", 2000));
            projects.Add(Placed(Cal, "add_bill cook simple meal at fueled stove keep 10", 3000));

            IReadOnlyList<SharedProject> seen = projects.ByOthers(Ann, 3000 + 5 * GameTime.TicksPerHour);

            Assert.Equal(new[]
            {
                new SharedProject("Cal", "add_bill cook simple meal at fueled stove keep 10", 5),
                new SharedProject("Bo", "build_room 108 124 3 3", 5),
            }, seen);
        }

        [Fact]
        public void AProjectOlderThanADayIsNoLongerShownOrKept()
        {
            var projects = new SharedProjects();
            projects.Add(Placed(Bo, "build_room 108 124 3 3", 0));

            Assert.Single(projects.ByOthers(Ann, GameTime.TicksPerDay - 1));
            Assert.Empty(projects.ByOthers(Ann, GameTime.TicksPerDay));

            projects.Add(Placed(Cal, "start_research battery", GameTime.TicksPerDay));
            Assert.Equal(new[] { "start_research battery" }, projects.Placed.Select(project => project.Action));
        }

        [Fact]
        public void TheSameProjectPlacedAgainIsKeptOnceAtItsLatestTime()
        {
            var projects = new SharedProjects();
            PlacedProject room = Placed(Bo, "build_room 108 124 3 3", 1000);
            projects.Add(room);
            projects.Add(room with { Tick = 4000 });
            projects.Add(room with { Tick = 4000 });

            Assert.Equal(new[] { room with { Tick = 4000 } }, projects.Placed);
        }

        [Fact]
        public void TheSameActionByAnotherColonistIsItsOwnProject()
        {
            var projects = new SharedProjects();
            projects.Add(Placed(Bo, "start_research battery", 1000));
            projects.Add(Placed(Cal, "start_research battery", 2000));

            Assert.Equal(2, projects.ByOthers(Ann, 2000).Count);
        }

        [Fact]
        public void NoMoreThanTheCapIsShown()
        {
            var projects = new SharedProjects();
            for (int step = 0; step < SharedProjects.MostShown + 5; step++)
                projects.Add(Placed(Bo, "build bed " + step + " 10", step));

            IReadOnlyList<SharedProject> seen = projects.ByOthers(Ann, 100);

            Assert.Equal(SharedProjects.MostShown, seen.Count);
            Assert.Equal("build bed " + (SharedProjects.MostShown + 4) + " 10", seen[0].Action);
        }

        [Fact]
        public void AfterAnyAddsEveryKeptProjectIsUniqueForItsPlacerAndWithinADayOfTheLastAdd()
        {
            var random = new Random(7);
            for (int trial = 0; trial < 200; trial++)
            {
                var projects = new SharedProjects();
                int tick = 0;
                for (int step = 0; step < 30; step++)
                {
                    tick += random.Next(0, GameTime.TicksPerDay / 3);
                    projects.Add(Placed(random.Next(1, 4), "build bed " + random.Next(0, 4) + " 10", tick));
                }

                Assert.All(projects.Placed, project => Assert.True(tick - project.Tick < SharedProjects.TicksRemembered, trial + ": " + project));
                Assert.Equal(projects.Placed.Count, projects.Placed.Select(project => (project.PlacerId, project.Action)).Distinct().Count());
            }
        }

        [Fact]
        public void SavedProjectsComeBackAsTheyWere()
        {
            PlacedProject[] saved = { Placed(Bo, "build_room 108 124 3 3", 1000), Placed(Cal, "start_research battery", 2000) };

            Assert.Equal(saved, new SharedProjects(saved).Placed);
        }

        [Fact]
        public void ThePromptListsTheProjectsOthersPlacedWithWhoAndHowLongAgo()
        {
            var memory = new MindMemory("", "", new string[0], new RememberedFailure[0], new DecisionNote[0])
            {
                OthersProjects = new[] { new SharedProject("Bo", "build_room 108 124 3 3", 0), new SharedProject("Cal", "start_research battery", 3) },
            };

            string message = PawnPrompt.UserMessage("You are Ann.", memory);

            Assert.Contains("Projects other colonists placed in the last day", message);
            Assert.Contains("Bo, less than an hour ago: build_room 108 124 3 3", message);
            Assert.Contains("Cal, 3 hours ago: start_research battery", message);
        }

        [Fact]
        public void APromptWithNoProjectsByOthersHasNoProjectBlock()
        {
            var memory = new MindMemory("", "", new string[0], new RememberedFailure[0], new DecisionNote[0]);

            Assert.DoesNotContain("Projects other colonists placed", PawnPrompt.UserMessage("You are Ann.", memory));
        }

        [Fact]
        public void EveryActionThatChangesTheColonyForOthersIsAProject()
        {
            Assert.IsAssignableFrom<ColonyProject>(PlaceZone.Spanning(ZoneKind.Growing, 1, 1, 2, 2));
            Assert.IsAssignableFrom<ColonyProject>(new PlaceBuilding("bed", 1, 1));
            Assert.IsAssignableFrom<ColonyProject>(new PlaceRoom(1, 1, 3, 3));
            Assert.IsAssignableFrom<ColonyProject>(new AddBill("cook simple meal", "fueled stove", 10));
            Assert.IsAssignableFrom<ColonyProject>(new StartResearch("battery"));
            Assert.IsNotAssignableFrom<ColonyProject>(new KeepGoing());
        }
    }
}
