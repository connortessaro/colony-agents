using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ScheduleRulesTests
    {
        private static ColonistAction Made(string arguments)
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("set_schedule", arguments), ToolSets.Pawn, out ColonistAction? action, out string error), error);
            return action!;
        }

        private static string ErrorFor(string arguments)
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("set_schedule", arguments), ToolSets.Pawn, out _, out string error));
            return error;
        }

        [Fact]
        public void AToolCallSetsARangeOfTheColonistsOwnHoursToAKind()
        {
            Assert.Equal(new SetSchedule(22, 5, ScheduleKind.Sleep), Made(@"{""from_hour"":22,""to_hour"":5,""kind"":""sleep""}"));
            Assert.Equal(new SetSchedule(18, 20, ScheduleKind.Joy), Made(@"{""from_hour"":18,""to_hour"":20,""kind"":""Recreation""}"));
            Assert.Equal(new SetSchedule(18, 20, ScheduleKind.Joy), Made(@"{""from_hour"":""18"",""to_hour"":20,""kind"":""joy""}"));
        }

        [Fact]
        public void AnHourOutsideTheDayOrAnUnknownKindIsRefusedNamingWhatIsAllowed()
        {
            Assert.Contains("0 to 23", ErrorFor(@"{""from_hour"":22,""to_hour"":24,""kind"":""sleep""}"));
            string unknownKind = ErrorFor(@"{""from_hour"":1,""to_hour"":2,""kind"":""party""}");
            foreach (string kind in new[] { "sleep", "work", "recreation", "anything" })
                Assert.Contains(kind, unknownKind);
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameAsTheActionWritesIt()
        {
            var action = new SetSchedule(22, 5, ScheduleKind.Joy);

            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out string error), error);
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
        public void SettingTheSameHoursTwiceGivesTheSameDay()
        {
            IReadOnlyList<ScheduleKind> once = ScheduleRules.Set(ScheduleRules.Default, 20, 2, ScheduleKind.Joy);

            Assert.Equal(once, ScheduleRules.Set(once, 20, 2, ScheduleKind.Joy));
        }

        [Fact]
        public void ADayLeftWithTooLittleSleepIsRefusedNamingTheHoursLeftAndTheLeast()
        {
            IReadOnlyList<ScheduleKind> after = ScheduleRules.Set(ScheduleRules.Default, 0, 23, ScheduleKind.Work);

            string? refusal = ScheduleRules.TooLittleSleep(ScheduleRules.Default, after);

            Assert.NotNull(refusal);
            Assert.Contains("0 sleep hours", refusal);
            Assert.Contains(ScheduleRules.FewestSleepHours.ToString(), refusal);
        }

        [Fact]
        public void ADayWithEnoughSleepPasses()
        {
            Assert.Null(ScheduleRules.TooLittleSleep(ScheduleRules.Default, ScheduleRules.Default));
            Assert.Null(ScheduleRules.TooLittleSleep(ScheduleRules.Default, ScheduleRules.Set(ScheduleRules.Default, 6, 21, ScheduleKind.Work)));
            Assert.NotNull(ScheduleRules.TooLittleSleep(ScheduleRules.Default, ScheduleRules.Set(ScheduleRules.Default, 22, 2, ScheduleKind.Anything)));
        }

        [Fact]
        public void ADayThatAlreadyHasTooLittleSleepTakesChangesThatKeepOrAddSleepAndRefusesOnesThatCutMore()
        {
            IReadOnlyList<ScheduleKind> shortNights = ScheduleRules.Set(ScheduleRules.Default, 22, 2, ScheduleKind.Anything);

            Assert.Null(ScheduleRules.TooLittleSleep(shortNights, ScheduleRules.Set(shortNights, 2, 2, ScheduleKind.Sleep)));
            Assert.Null(ScheduleRules.TooLittleSleep(shortNights, ScheduleRules.Set(shortNights, 10, 12, ScheduleKind.Work)));
            string? refusal = ScheduleRules.TooLittleSleep(shortNights, ScheduleRules.Set(shortNights, 3, 3, ScheduleKind.Work));
            Assert.NotNull(refusal);
            Assert.Contains("2 sleep hours", refusal);
        }

        [Fact]
        public void TheResultNamesTheHoursTheKindAndTheWholeNewDay()
        {
            IReadOnlyList<ScheduleKind> after = ScheduleRules.Set(ScheduleRules.Default, 18, 20, ScheduleKind.Joy);

            string done = ScheduleRules.Done(18, 20, ScheduleKind.Joy, after);

            Assert.Contains("18-20", done);
            Assert.Contains("recreation", done);
            Assert.Contains(ScheduleRules.Describe(after), done);
        }
    }
}
