using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class RecentDecisionsTests
    {
        [Fact]
        public void OnlyTheLastFiveDecisionsAreKept()
        {
            var recent = new RecentDecisions();

            for (int number = 1; number <= 7; number++)
                recent.Add(new DecisionNote("goto " + number + " 0", "Done"));

            Assert.Equal(5, recent.Notes.Count);
            Assert.Equal("goto 3 0", recent.Notes[0].Action);
            Assert.Equal("goto 7 0", recent.Notes[4].Action);
        }

        [Fact]
        public void EndingARunJobFillsEveryNoteStillRunning()
        {
            var recent = new RecentDecisions();
            recent.Add(new DecisionNote("goto 1 0", "Done: walking", JobEnding.StillRunning));
            recent.Add(new DecisionNote("goto 1 0", "Done: walking", JobEnding.StillRunning));

            recent.EndRunning("finished");

            Assert.Equal("finished", recent.Notes[0].Ending);
            Assert.Equal("finished", recent.Notes[1].Ending);
        }

        [Fact]
        public void EndingARunJobLeavesRefusedAndFinishedNotesAlone()
        {
            var recent = new RecentDecisions();
            recent.Add(new DecisionNote("eat", "Refused: you are not hungry"));
            recent.Add(new DecisionNote("goto 1 0", "Done: walking", "finished"));
            recent.Add(new DecisionNote("rest", "Done: going to bed", JobEnding.StillRunning));

            recent.EndRunning("interrupted by something else");

            Assert.Equal("", recent.Notes[0].Ending);
            Assert.Equal("finished", recent.Notes[1].Ending);
            Assert.Equal("interrupted by something else", recent.Notes[2].Ending);
        }
    }
}
