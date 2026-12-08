using System;
using System.Linq;
using System.Text.Json;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class GoalsTests
    {
        private static OverseerFacts Facts => new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 10, 10);

        private static ColonistAction Made(string name, string arguments)
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall(name, arguments), ToolSets.Overseer, out ColonistAction? action, out string error), error);
            return action!;
        }

        private static ColonistAction Parsed(string line)
        {
            Assert.True(ActionText.TryParse(line, out ColonistAction? action, out string error), error);
            return action!;
        }

        private static Done SetDone(GoalList goals, GoalTerm term, string text, int day = 1)
        {
            return Assert.IsType<Done>(goals.Set(new SetGoal(term, text, "it is so"), day, out _));
        }

        [Fact]
        public void SetGoalTakesATermTheGoalAndHowToTellItIsDone()
        {
            Assert.Equal(new SetGoal(GoalTerm.Short, "build a kitchen", "a stove stands indoors"),
                Made("set_goal", @"{""term"":""short"",""goal"":""build a kitchen"",""done_when"":""a stove stands indoors""}"));
            Assert.Equal(new SetGoal(GoalTerm.Long, "survive the winter", "day 60 with everyone alive"),
                Parsed("set_goal long survive the winter done when day 60 with everyone alive"));
        }

        [Fact]
        public void SetGoalRefusesATermThatIsNeitherLongNorShort()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("set_goal", @"{""term"":""medium"",""goal"":""x"",""done_when"":""y""}"), ToolSets.Overseer, out _, out string error));
            Assert.Contains("long", error);
            Assert.Contains("short", error);
            Assert.False(ActionText.TryParse("set_goal short build a kitchen", out _, out string lineError));
            Assert.Contains("done when", lineError);
        }

        [Fact]
        public void CloseGoalTakesTheNumberDoneOrDroppedAndANote()
        {
            Assert.Equal(new CloseGoal(2, GoalEnding.Done, "the kitchen stands"),
                Made("close_goal", @"{""number"":2,""outcome"":""done"",""note"":""the kitchen stands""}"));
            Assert.Equal(new CloseGoal(3, GoalEnding.Dropped, "no steel"), Parsed("close_goal 3 dropped no steel"));
        }

        [Fact]
        public void GoalsAreNumberedInTheOrderTheyAreSet()
        {
            var goals = new GoalList();
            goals.Set(new SetGoal(GoalTerm.Long, "survive", "day 60"), 1, out GoalChange? first);
            goals.Set(new SetGoal(GoalTerm.Short, "kitchen", "stove indoors"), 2, out GoalChange? second);

            Assert.Equal(new[] { 1, 2 }, goals.Open.Select(goal => goal.Number));
            Assert.Equal(1, first!.Goal.Number);
            Assert.Null(first.Ending);
            Assert.Equal(new Goal(2, GoalTerm.Short, "kitchen", "stove indoors", 2), second!.Goal);
        }

        [Fact]
        public void PastTheCapASetGoalIsRefusedNamingTheOpenGoalsOfThatTerm()
        {
            var goals = new GoalList();
            for (int index = 0; index < GoalList.MostLong; index++)
                SetDone(goals, GoalTerm.Long, "long goal " + index);
            SetDone(goals, GoalTerm.Short, "a short goal");

            Refused refused = Assert.IsType<Refused>(goals.Set(new SetGoal(GoalTerm.Long, "one too many", "never"), 1, out GoalChange? change));

            Assert.Null(change);
            Assert.Contains("#1", refused.Reason);
            Assert.Contains("#3", refused.Reason);
            Assert.DoesNotContain("#4", refused.Reason);
            Assert.Contains("close_goal", refused.Reason);
            Assert.Equal(GoalList.MostLong + 1, goals.Open.Count);
            Assert.IsType<Done>(goals.Set(new SetGoal(GoalTerm.Short, "still room", "yes"), 1, out _));
        }

        [Fact]
        public void ClosingAGoalRemovesItAndSaysHowItEnded()
        {
            var goals = new GoalList();
            SetDone(goals, GoalTerm.Short, "kitchen");
            SetDone(goals, GoalTerm.Short, "beds");

            Done done = Assert.IsType<Done>(goals.Close(new CloseGoal(1, GoalEnding.Done, "stove stands"), 4, out GoalChange? change));

            Assert.Equal(new[] { 2 }, goals.Open.Select(goal => goal.Number));
            Assert.Equal(GoalEnding.Done, change!.Ending);
            Assert.Equal("stove stands", change.Note);
            Assert.Equal(4, change.Day);
            Assert.Contains("#1", done.Description);
        }

        [Fact]
        public void ClosingAGoalThatIsNotOpenIsRefusedNamingTheOpenOnes()
        {
            var goals = new GoalList();
            SetDone(goals, GoalTerm.Short, "kitchen");

            Refused refused = Assert.IsType<Refused>(goals.Close(new CloseGoal(9, GoalEnding.Dropped, "x"), 1, out GoalChange? change));

            Assert.Null(change);
            Assert.Contains("#9", refused.Reason);
            Assert.Contains("#1", refused.Reason);
        }

        [Fact]
        public void NumbersGoOnAfterAGoalIsClosedAndAfterRestoring()
        {
            var goals = new GoalList();
            SetDone(goals, GoalTerm.Short, "kitchen");
            goals.Close(new CloseGoal(1, GoalEnding.Done, "ok"), 1, out _);
            SetDone(goals, GoalTerm.Short, "beds");

            var restored = new GoalList();
            restored.Restore(goals.Open, goals.NextNumber);
            restored.Set(new SetGoal(GoalTerm.Long, "winter", "day 60"), 3, out GoalChange? change);

            Assert.Equal(new[] { 2, 3 }, restored.Open.Select(goal => goal.Number));
            Assert.Equal(3, change!.Goal.Number);
        }

        [Fact]
        public void GoalTextIsCutToItsLimit()
        {
            var goals = new GoalList();
            goals.Set(new SetGoal(GoalTerm.Short, new string('a', 500), new string('b', 500)), 1, out GoalChange? change);

            Assert.Equal(GoalList.MostTextCharacters, change!.Goal.Text.Length);
            Assert.Equal(GoalList.MostTextCharacters, change.Goal.DoneWhen.Length);
        }

        [Fact]
        public void TheGoalsSectionShowsNumberAgeAndDoneWhen()
        {
            var goals = new[]
            {
                new Goal(1, GoalTerm.Long, "Survive the winter", "day 60 with everyone alive", 2),
                new Goal(4, GoalTerm.Short, "Build a kitchen", "a stove stands indoors", 9),
            };

            string section = GoalList.Section(goals, 10);

            string longLine = section.Split('\n').Single(line => line.Contains("Survive the winter"));
            Assert.Contains("#1", longLine);
            Assert.Contains("8 days", longLine);
            Assert.Contains("day 60 with everyone alive", longLine);
            string shortLine = section.Split('\n').Single(line => line.Contains("Build a kitchen"));
            Assert.Contains("#4", shortLine);
            Assert.Contains("1 day", shortLine);
            Assert.Contains("a stove stands indoors", shortLine);
            Assert.DoesNotContain("set_goal", section);
        }

        [Fact]
        public void WithoutGoalsTheSectionSaysSoAndPointsToSetGoal()
        {
            string section = GoalList.Section(Array.Empty<Goal>(), 3);

            Assert.Contains("none", section);
            Assert.Contains("set_goal", section);
        }

        [Fact]
        public void GoalsComeFirstInTheOverseerMessage()
        {
            var memory = new OverseerMemory(Array.Empty<DecisionNote>())
            {
                Goals = new[] { new Goal(1, GoalTerm.Long, "Survive the winter", "day 60", 1) },
                Today = 3,
            };

            string message = OverseerText.UserMessage(Facts, memory);

            int goal = message.IndexOf("Survive the winter", StringComparison.Ordinal);
            Assert.True(goal >= 0);
            Assert.True(goal < message.IndexOf("Colonists:", StringComparison.Ordinal));
            Assert.True(goal < message.IndexOf(TroubleRules.Section(Array.Empty<Trouble>()), StringComparison.Ordinal));
        }

        [Fact]
        public void TheOverseerHasNoPlanRiderButColonistsKeepTheirs()
        {
            Assert.DoesNotContain("plan", ToolNames(ToolSets.Overseer, "wait"));
            Assert.Contains("plan", ToolNames(ToolSets.Pawn, "keep_going"));
            Assert.DoesNotContain("plan note", OverseerText.SystemFor(ToolSets.Overseer));
        }

        [Fact]
        public void TheOverseerIsToldToSetAndCloseGoals()
        {
            Assert.Contains("set_goal", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("close_goal", OverseerText.SystemFor(ToolSets.Overseer));
        }

        private static string[] ToolNames(ToolSet tools, string tool)
        {
            using JsonDocument schema = JsonDocument.Parse(tools.Schema().ToJsonString());
            JsonElement found = schema.RootElement.EnumerateArray().Single(each => each.GetProperty("function").GetProperty("name").GetString() == tool);
            return found.GetProperty("function").GetProperty("parameters").GetProperty("properties").EnumerateObject().Select(property => property.Name).ToArray();
        }
    }
}
