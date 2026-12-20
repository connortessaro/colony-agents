using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class DecisionHistoryTests
    {
        private static MindDecision Decision(int tick, string action, string result, string thought = "", string modelSaid = "")
        {
            return new MindDecision(tick, "Nash", "PROMPT", "model", "", modelSaid, action, result, 100, new TokenUsage(1, 1), "", new Riders(thought, "", ""));
        }

        [Fact]
        public void EveryDecisionIsShownNewestFirstWithItsActionResultAndThought()
        {
            var history = new DecisionHistory();

            history.Add(DecisionHistory.From(Decision(60, "eat", "Done: eating simple meal", "I am hungry."), startedJob: true));
            history.Add(DecisionHistory.From(Decision(120, "keep_going", "Done: you keep doing what you were doing", "I keep at it."), startedJob: false));

            Assert.Equal(new[] { 120, 60 }, history.NewestFirst.Select(shown => shown.Tick));
            ShownDecision eat = history.NewestFirst[1];
            Assert.Equal(("eat", "Done: eating simple meal", "I am hungry.", JobEnding.StillRunning), (eat.Action, eat.Result, eat.Thought, eat.Ending));
        }

        [Fact]
        public void ARepeatedDecisionIsShownEachTime()
        {
            var history = new DecisionHistory();

            for (int tick = 1; tick <= 3; tick++)
                history.Add(DecisionHistory.From(Decision(tick, "keep_going", "Done: you keep doing what you were doing"), startedJob: false));

            Assert.Equal(3, history.NewestFirst.Count);
        }

        [Fact]
        public void AnAnswerWithoutAToolShowsWhatTheModelSaid()
        {
            ShownDecision shown = DecisionHistory.From(Decision(60, "", "no action: the model answered with text and no tool call", modelSaid: "I should eat soon."), startedJob: false);

            Assert.Equal("I should eat soon.", shown.Thought);
        }

        [Fact]
        public void OnlyTheLatestDecisionsAreShown()
        {
            var history = new DecisionHistory();

            for (int tick = 1; tick <= DecisionHistory.MostShown + 5; tick++)
                history.Add(new ShownDecision(tick, "keep_going", "Done", "", ""));

            Assert.Equal(DecisionHistory.MostShown, history.OldestFirst.Count);
            Assert.Equal(6, history.OldestFirst[0].Tick);
        }

        [Fact]
        public void AStartedJobShowsHowItEnded()
        {
            var history = new DecisionHistory();
            history.Add(new ShownDecision(60, "eat", "Done: eating simple meal", "", JobEnding.StillRunning));

            history.EndRunning("finished");

            Assert.Equal("finished", history.OldestFirst[0].Ending);
        }

        [Fact]
        public void AJobStillRunningAtSaveTimeHasAnUnknownEndingAfterTheLoad()
        {
            var history = new DecisionHistory();

            history.AddSaved(new[] { new ShownDecision(60, "eat", "Done: eating simple meal", "", JobEnding.StillRunning) });

            Assert.Equal(JobEnding.NotKnownAfterLoad, history.OldestFirst[0].Ending);
        }
    }
}
