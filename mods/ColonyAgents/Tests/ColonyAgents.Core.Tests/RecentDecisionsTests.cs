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
        public void AnOverlongActionOrResultIsCutBeforeItIsKept()
        {
            var recent = new RecentDecisions();

            recent.Add(new DecisionNote(new string('a', 8000), new string('b', 8000)));

            Assert.Equal(RecentDecisions.MostActionCharacters, recent.Notes[0].Action.Length);
            Assert.EndsWith("...", recent.Notes[0].Action);
            Assert.Equal(RecentDecisions.MostResultCharacters, recent.Notes[0].Result.Length);
            Assert.EndsWith("...", recent.Notes[0].Result);
        }

        [Fact]
        public void DecisionTextDropsCharactersTheSaveFileCannotHold()
        {
            var recent = new RecentDecisions();

            recent.Add(new DecisionNote("note\u0001", "Refused: bad\u0002 text"));

            Assert.Equal("note", recent.Notes[0].Action);
            Assert.Equal("Refused: bad text", recent.Notes[0].Result);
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

        [Fact]
        public void DecisionsFromASaveKeepTheirTextAndOnlyTheLastFive()
        {
            var recent = new RecentDecisions();
            var saved = new[]
            {
                new DecisionNote("goto 1 0", "Done: walking", "finished"),
                new DecisionNote("goto 2 0", "Done: walking", "finished"),
                new DecisionNote("eat", "Refused: you are not hungry"),
                new DecisionNote("note", "Done: saved your plan note"),
                new DecisionNote("goto 5 0", "Done: walking", "failed, it could not find a path"),
                new DecisionNote("rest", "Done: going to bed", "interrupted by something else"),
            };

            recent.AddSaved(saved);

            Assert.Equal(saved[1..], recent.Notes);
        }

        [Fact]
        public void ADecisionStillRunningWhenTheGameWasSavedSaysItsOutcomeIsNotKnown()
        {
            var recent = new RecentDecisions();

            recent.AddSaved(new[] { new DecisionNote("rest", "Done: going to bed", JobEnding.StillRunning) });

            Assert.Equal("not known, the game was saved and loaded while it ran", recent.Notes[0].Ending);
        }
    }
}
