using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ScheduleTests
    {
        private static readonly string[] Colonists = { "Ana", "Bo", "Cid" };

        private static IReadOnlyList<ScheduleKind> Day(int sleepFrom, int sleepTo) => ScheduleRules.Set(ScheduleRules.Default, sleepFrom, sleepTo, ScheduleKind.Sleep);

        [Fact]
        public void AToolCallSetsAColonistsHoursToAKind()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("schedule", @"{""colonist"":""Ana"",""from_hour"":22,""to_hour"":5,""kind"":""sleep""}"), ToolSets.Overseer, out ColonistAction? action, out _));
            Assert.Equal(new SetSchedule("Ana", 22, 5, ScheduleKind.Sleep), action);
        }

        [Fact]
        public void RecreationIsReadAsJoy()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("schedule", @"{""colonist"":""all"",""from_hour"":18,""to_hour"":20,""kind"":""recreation""}"), ToolSets.Overseer, out ColonistAction? action, out _));
            Assert.Equal(new SetSchedule("all", 18, 20, ScheduleKind.Joy), action);
        }

        [Fact]
        public void AnHourOutsideTheDayIsRefused()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("schedule", @"{""colonist"":""Ana"",""from_hour"":22,""to_hour"":24,""kind"":""sleep""}"), ToolSets.Overseer, out _, out string error));
            Assert.Contains("23", error);
        }

        [Fact]
        public void AnUnknownKindIsRefusedNamingTheKinds()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("schedule", @"{""colonist"":""Ana"",""from_hour"":1,""to_hour"":2,""kind"":""party""}"), ToolSets.Overseer, out _, out string error));
            foreach (string kind in new[] { "sleep", "work", "joy", "anything" })
                Assert.Contains(kind, error);
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameOrder()
        {
            Assert.True(ActionText.TryParse("schedule Ana 22 5 sleep", out ColonistAction? action, out _));
            Assert.Equal(new SetSchedule("Ana", 22, 5, ScheduleKind.Sleep), action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
        }

        [Fact]
        public void HoursRunPastMidnightWhenTheyEndBeforeTheyStart()
        {
            Assert.Equal(new[] { 22, 23, 0, 1, 2 }, ScheduleRules.Hours(22, 2));
            Assert.Equal(new[] { 8, 9, 10 }, ScheduleRules.Hours(8, 10));
            Assert.Equal(new[] { 8 }, ScheduleRules.Hours(8, 8));
        }

        [Fact]
        public void SettingHoursChangesOnlyThoseHours()
        {
            IReadOnlyList<ScheduleKind> day = ScheduleRules.Set(ScheduleRules.Default, 8, 17, ScheduleKind.Work);

            Assert.All(Enumerable.Range(8, 10), hour => Assert.Equal(ScheduleKind.Work, day[hour]));
            Assert.Equal(ScheduleKind.Anything, day[7]);
            Assert.Equal(ScheduleKind.Sleep, day[23]);
            Assert.Equal(ScheduleKind.Anything, ScheduleRules.Default[8]);
        }

        [Fact]
        public void TheDefaultDayIsSleepFromTenAtNightToFiveAndAnythingElse()
        {
            Assert.Equal(24, ScheduleRules.Default.Count);
            Assert.Equal(ScheduleKind.Sleep, ScheduleRules.Default[22]);
            Assert.Equal(ScheduleKind.Sleep, ScheduleRules.Default[5]);
            Assert.Equal(ScheduleKind.Anything, ScheduleRules.Default[6]);
            Assert.Equal(ScheduleKind.Anything, ScheduleRules.Default[21]);
        }

        [Fact]
        public void ADayIsDescribedAsRunsOfHoursJoinedAcrossMidnight()
        {
            string described = ScheduleRules.Describe(Day(20, 7));

            Assert.Contains("sleep 20-7", described);
            Assert.Contains("anything 8-19", described);
        }

        [Fact]
        public void AllPicksEveryColonist()
        {
            Assert.Equal(Colonists, Assert.IsType<ColonistsFound>(ColonistsPicking.Pick("all", Colonists)).Names);
            Assert.Equal(Colonists, Assert.IsType<ColonistsFound>(ColonistsPicking.Pick("everyone", Colonists)).Names);
            Assert.Equal(new[] { "Bo" }, Assert.IsType<ColonistsFound>(ColonistsPicking.Pick("bo", Colonists)).Names);
        }

        [Fact]
        public void AnUnknownColonistIsRefusedNamingTheColonists()
        {
            string reason = Assert.IsType<ColonistsRefused>(ColonistsPicking.Pick("Dee", Colonists)).Reason;

            Assert.Contains("Dee", reason);
            Assert.All(Colonists, name => Assert.Contains(name, reason));
        }

        [Fact]
        public void TheDoneTextNamesTheColonistsHoursAndKind()
        {
            string done = ScheduleRules.Done(new[] { "Ana", "Bo" }, 22, 5, ScheduleKind.Sleep);

            Assert.Contains("Ana", done);
            Assert.Contains("Bo", done);
            Assert.Contains("22", done);
            Assert.Contains("5", done);
            Assert.Contains("sleep", done);
        }

        [Fact]
        public void OnlySchedulesThatDifferFromTheDefaultAreListed()
        {
            var facts = new RoutineFacts(
                new[] { new ColonistRoutine("Ana", ScheduleRules.Default, null), new ColonistRoutine("Bo", Day(20, 7), null) },
                new[] { new AreaReading("Home", 400, IsHome: true) });

            string section = SchedulesAndAreasText.Section(facts);

            Assert.DoesNotContain("Ana", section);
            Assert.Contains("sleep 20-7", section.Split('\n').Single(line => line.Contains("Bo")));
        }

        [Fact]
        public void TheOverseerIsToldToUseSchedulesAndAreas()
        {
            Assert.Contains("schedule", OverseerText.System);
            Assert.Contains("restrict", OverseerText.System);
            Assert.Contains("allowed_area", OverseerText.System);
        }
    }
}
