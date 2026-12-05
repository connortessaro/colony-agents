using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class RecentDecisionsTests
    {
        [Fact]
        public void OnlyTheLastEightDecisionsAreKept()
        {
            var recent = new RecentDecisions();

            for (int number = 1; number <= 10; number++)
                recent.Add(new DecisionNote("goto " + number + " 0", new Done("")));

            Assert.Equal(8, recent.Notes.Count);
            Assert.Equal("goto 3 0", recent.Notes[0].Action);
            Assert.Equal("goto 10 0", recent.Notes[7].Action);
        }

        [Fact]
        public void ConsecutiveIdenticalDecisionsCollapseIntoOneWithACount()
        {
            var recent = new RecentDecisions();

            for (int time = 1; time <= 9; time++)
                recent.Add(new DecisionNote("eat", new Refused("there is no food you can reach")));

            Assert.Equal(9, Assert.Single(recent.Notes).Times);
        }

        [Fact]
        public void TheSameDecisionAfterADifferentOneIsNotCollapsed()
        {
            var recent = new RecentDecisions();

            recent.Add(new DecisionNote("eat", new Refused("there is no food you can reach")));
            recent.Add(new DecisionNote("goto 1 0", new Done("walking")));
            recent.Add(new DecisionNote("eat", new Refused("there is no food you can reach")));
            recent.Add(new DecisionNote("eat", new Refused("you are not hungry")));

            Assert.Equal(new[] { 1, 1, 1, 1 }, recent.Notes.Select(note => note.Times));
        }

        [Fact]
        public void KeepGoingTakesNoSlot()
        {
            var recent = new RecentDecisions();
            recent.Add(new DecisionNote("keep going", new Done("you keep doing what you were doing")));
            recent.Add(new DecisionNote("keep going", new Done("you keep doing what you were doing")));
            recent.Add(new DecisionNote("keep going", new Done("you keep doing what you were doing")));

            for (int number = 1; number <= 8; number++)
                recent.Add(new DecisionNote("goto " + number + " 0", new Done("")));

            Assert.Equal(9, recent.Notes.Count);
            Assert.Equal(3, recent.Notes[0].Times);
            Assert.Equal("goto 1 0", recent.Notes[1].Action);
        }

        [Fact]
        public void OnlyTheLatestRunOfKeepGoingIsKept()
        {
            var recent = new RecentDecisions();
            recent.Add(new DecisionNote("keep going", new Done("you keep doing what you were doing")));
            recent.Add(new DecisionNote("goto 1 0", new Done("")));
            recent.Add(new DecisionNote("keep going", new Done("you keep doing what you were doing")));
            recent.Add(new DecisionNote("keep going", new Done("you keep doing what you were doing")));

            Assert.Equal(new[] { "goto 1 0", "keep going" }, recent.Notes.Select(note => note.Action));
            Assert.Equal(2, recent.Notes[1].Times);
        }

        [Fact]
        public void AnOverlongActionOrResultIsCutBeforeItIsKept()
        {
            var recent = new RecentDecisions();

            recent.Add(new DecisionNote(new string('a', 8000), new Refused(new string('b', 8000))));
            recent.Add(new DecisionNote("goto 1 0", new Done(new string('c', 8000))));

            Assert.Equal(RecentDecisions.MostActionCharacters, recent.Notes[0].Action.Length);
            Assert.EndsWith("...", recent.Notes[0].Action);
            foreach (DecisionNote note in recent.Notes)
            {
                string resultText = ActionText.FormatResult(note.Result);
                Assert.Equal(RecentDecisions.MostResultCharacters, resultText.Length);
                Assert.EndsWith("...", resultText);
            }
        }

        [Fact]
        public void DecisionTextDropsCharactersTheSaveFileCannotHold()
        {
            var recent = new RecentDecisions();

            recent.Add(new DecisionNote("note\u0001", new Refused("bad\u0002 text")));

            Assert.Equal("note", recent.Notes[0].Action);
            Assert.Equal(new Refused("bad text"), recent.Notes[0].Result);
        }

        [Fact]
        public void EndingARunJobFillsEveryNoteStillRunning()
        {
            var recent = new RecentDecisions();
            recent.Add(new DecisionNote("goto 1 0", new Done("walking"), JobEnding.StillRunning));
            recent.Add(new DecisionNote("goto 2 0", new Done("walking"), JobEnding.StillRunning));

            recent.EndRunning("finished");

            Assert.Equal("finished", recent.Notes[0].Ending);
            Assert.Equal("finished", recent.Notes[1].Ending);
        }

        [Fact]
        public void EndingARunJobLeavesRefusedAndFinishedNotesAlone()
        {
            var recent = new RecentDecisions();
            recent.Add(new DecisionNote("eat", new Refused("you are not hungry")));
            recent.Add(new DecisionNote("goto 1 0", new Done("walking"), "finished"));
            recent.Add(new DecisionNote("rest", new Done("going to bed"), JobEnding.StillRunning));

            recent.EndRunning("interrupted by something else");

            Assert.Equal("", recent.Notes[0].Ending);
            Assert.Equal("finished", recent.Notes[1].Ending);
            Assert.Equal("interrupted by something else", recent.Notes[2].Ending);
        }

        [Fact]
        public void DecisionsFromASaveKeepTheirTextTheirCountAndOnlyTheLastEight()
        {
            var recent = new RecentDecisions();
            var saved = new[]
            {
                new DecisionNote("goto 1 0", new Done("walking"), "finished"),
                new DecisionNote("goto 2 0", new Done("walking"), "finished"),
                new DecisionNote("eat", new Refused("you are not hungry"), "", 4),
                new DecisionNote("hunt Hare", new Refused("you have no ranged weapon")),
                new DecisionNote("goto 5 0", new Done("walking"), "failed, it could not find a path"),
                new DecisionNote("goto 6 0", new Done("walking"), "finished"),
                new DecisionNote("goto 7 0", new Done("walking"), "finished"),
                new DecisionNote("goto 8 0", new Done("walking"), "finished"),
                new DecisionNote("rest", new Done("going to bed"), "interrupted by something else"),
            };

            recent.AddSaved(saved);

            Assert.Equal(saved[1..], recent.Notes);
        }

        [Fact]
        public void ADecisionStillRunningWhenTheGameWasSavedSaysItsOutcomeIsNotKnown()
        {
            var recent = new RecentDecisions();

            recent.AddSaved(new[] { new DecisionNote("rest", new Done("going to bed"), JobEnding.StillRunning) });

            Assert.Equal("not known, the game was saved and loaded while it ran", recent.Notes[0].Ending);
        }
    }
}
