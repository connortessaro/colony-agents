using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class DayLogTests
    {
        private static DayRecord BusyDay(int day) => new DayRecord(day)
        {
            Raids = day % 4 == 0 ? new[] { "Raid: Pirate gang" } : Array.Empty<string>(),
            HostilesKilled = day % 4 == 0 ? 4 : 0,
            HostilesFled = day % 4 == 0 ? 2 : 0,
            Downed = day % 4 == 0 ? new[] { "Anna" } : Array.Empty<string>(),
            BadlyHurt = day % 4 == 0 ? new[] { "Anna" } : Array.Empty<string>(),
            Died = day == 5 ? new[] { "Bob" } : Array.Empty<string>(),
            Joined = day == 9 ? new[] { "Cara" } : Array.Empty<string>(),
            Built = new[] { new BuiltCount("wall", 14), new BuiltCount("door", 2), new BuiltCount("wooden floor", 9) },
            GoalsSet = new[] { "#" + day + " short: build the next room" },
            GoalsClosed = day % 2 == 0 ? new[] { "#" + (day - 1) + " done" } : Array.Empty<string>(),
            EventsAnswered = day == 9 ? new[] { "accepted: Cara joins" } : Array.Empty<string>(),
        };

        [Fact]
        public void ADayLineNamesWhatHappened()
        {
            var day = new DayRecord(12)
            {
                Raids = new[] { "Raid: Pirate gang" },
                HostilesKilled = 4,
                HostilesDowned = 1,
                HostilesFled = 2,
                Downed = new[] { "Anna" },
                BadlyHurt = new[] { "Anna" },
                Died = new[] { "Bob" },
                Joined = new[] { "Cara" },
                Left = new[] { "Dan" },
                Built = new[] { new BuiltCount("wall", 12), new BuiltCount("door", 2) },
                GoalsSet = new[] { "#3 short: build a kitchen" },
                GoalsClosed = new[] { "#2 done" },
                EventsAnswered = new[] { "accepted: Cara joins" },
            };

            string line = DayLog.Line(day);

            Assert.DoesNotContain("\n", line);
            foreach (string fact in new[] { "Day 12", "Pirate gang", "4 killed", "1 downed", "2 fled", "Anna", "Bob", "Cara", "Dan", "12 wall", "2 door", "#3", "build a kitchen", "#2 done", "Cara joins" })
                Assert.Contains(fact, line);
        }

        [Fact]
        public void ADayWithNothingNotableIsShort()
        {
            Assert.True(DayLog.Line(new DayRecord(3)).Length < 20);
        }

        [Fact]
        public void TheLastSevenDaysAreShownInFullAndOlderDaysByTheWeek()
        {
            List<DayRecord> days = Enumerable.Range(1, 20).Select(BusyDay).ToList();

            string[] lines = DayLog.Section(days).Split('\n');

            Assert.Equal(DayLog.Header, lines[0]);
            Assert.Equal(Enumerable.Range(14, 7).Select(day => "Day " + day + ":"), lines.Where(line => line.TrimStart().StartsWith("Day ")).Select(line => line.Trim().Split(' ').Take(2).Aggregate((a, b) => a + " " + b)));
            Assert.Contains(lines, line => line.Contains("Days 1-7"));
            Assert.Contains(lines, line => line.Contains("Days 8-13"));
        }

        [Fact]
        public void AWeekLineKeepsWhoDiedAndJoinedAndCountsRaids()
        {
            string week = DayLog.WeekLine(Enumerable.Range(1, 7).Select(BusyDay).ToList());

            Assert.Contains("Bob", week);
            Assert.Contains("1 raid", week);
            Assert.Contains("4 killed", week);
            Assert.Contains("Anna", week);
            Assert.Contains("175", week);
        }

        [Fact]
        public void AtDaySixtyTheSectionStaysSmallAndStillKnowsDayFive()
        {
            List<DayRecord> days = Enumerable.Range(1, 59).Select(BusyDay).ToList();

            string section = DayLog.Section(days);

            Assert.True(section.Length < 3000, "day log section is " + section.Length + " characters");
            Assert.True(section.Split('\n').Length <= 1 + DayLog.FullDays + 8);
            Assert.Contains("Bob", section);
            Assert.Contains("Cara", section);
        }

        [Fact]
        public void AGoalChangeIsWrittenIntoTheDay()
        {
            var goal = new Goal(3, GoalTerm.Short, "build a kitchen", "a stove stands indoors", 4);

            DayRecord day = new DayRecord(4)
                .WithGoalChange(new GoalChange(goal, null, "", 4))
                .WithGoalChange(new GoalChange(goal, GoalEnding.Dropped, "no steel", 4));

            Assert.Contains("#3", day.GoalsSet.Single());
            Assert.Contains("build a kitchen", day.GoalsSet.Single());
            Assert.Contains("#3", day.GoalsClosed.Single());
            Assert.Contains("dropped", day.GoalsClosed.Single());
        }

        [Fact]
        public void ANameIsAddedOnceADay()
        {
            DayRecord day = new DayRecord(2) { Downed = DayRecord.With(DayRecord.With(Array.Empty<string>(), "Anna"), "Anna") };

            Assert.Equal(new[] { "Anna" }, day.Downed);
        }

        [Fact]
        public void TheMessageShowsTheDayLogBeforeMyOrders()
        {
            var memory = new OverseerMemory(new[] { new DecisionNote("wait", new Done("no new orders")) })
            {
                Days = new[] { new DayRecord(1) { Died = new[] { "Bob" } } },
            };

            string message = OverseerText.UserMessage(new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 0, 0), memory);

            int dayLog = message.IndexOf(DayLog.Header, StringComparison.Ordinal);
            Assert.True(dayLog > message.IndexOf("Colonists:", StringComparison.Ordinal));
            Assert.True(message.IndexOf("Bob", StringComparison.Ordinal) > dayLog);
            Assert.True(dayLog < message.IndexOf("wait: Done", StringComparison.Ordinal));
        }

        [Fact]
        public void TheOverseerIsToldWhereToReadEarlierDays()
        {
            Assert.Contains(DayLog.Header.TrimEnd(':'), OverseerText.SystemFor(ToolSets.Overseer));
        }

        [Fact]
        public void ADayLineIsLoggedAsJsonWithTheDayThatEnded()
        {
            JsonElement parsed = JsonDocument.Parse(MindLogLine.Day(300000, new DayRecord(5) { Died = new[] { "Bob" } })).RootElement;

            Assert.Equal(300000, parsed.GetProperty("tick").GetInt32());
            Assert.Equal("day", parsed.GetProperty("kind").GetString());
            Assert.Equal(5, parsed.GetProperty("dayEnded").GetInt32());
            Assert.Contains("Bob", parsed.GetProperty("line").GetString());
            Assert.False(parsed.TryGetProperty("model", out _));
        }

        [Fact]
        public void AGoalChangeIsLoggedAsJson()
        {
            var goal = new Goal(3, GoalTerm.Long, "survive the winter", "day 60 with everyone alive", 2);

            JsonElement set = JsonDocument.Parse(MindLogLine.Goal(130000, new GoalChange(goal, null, "", 3))).RootElement;
            JsonElement closed = JsonDocument.Parse(MindLogLine.Goal(140000, new GoalChange(goal, GoalEnding.Done, "all alive", 3))).RootElement;

            Assert.Equal("goal", set.GetProperty("kind").GetString());
            Assert.Equal("set", set.GetProperty("change").GetString());
            Assert.Equal(3, set.GetProperty("number").GetInt32());
            Assert.Equal("long", set.GetProperty("term").GetString());
            Assert.Equal("survive the winter", set.GetProperty("goal").GetString());
            Assert.Equal("day 60 with everyone alive", set.GetProperty("doneWhen").GetString());
            Assert.Equal("done", closed.GetProperty("change").GetString());
            Assert.Equal("all alive", closed.GetProperty("note").GetString());
            Assert.False(closed.TryGetProperty("model", out _));
        }
    }
}
