using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed class RecentDecisions
    {
        public const int MostRemembered = 8;
        public const int MostActionCharacters = 200;
        public const int MostResultCharacters = 300;

        private static readonly string KeepGoingAction = ActionText.Format(new KeepGoing());

        private readonly List<DecisionNote> notes = new List<DecisionNote>();
        private readonly int mostRemembered;

        public RecentDecisions(int mostRemembered = MostRemembered)
        {
            this.mostRemembered = mostRemembered;
        }

        public IReadOnlyList<DecisionNote> Notes => notes;

        public void Add(DecisionNote note)
        {
            DecisionNote cleaned = note with
            {
                Action = SafeText.Cap(SafeText.WithoutInvalidXml(note.Action), MostActionCharacters),
                Result = SafeText.Cap(SafeText.WithoutInvalidXml(note.Result), MostResultCharacters),
                Times = Math.Max(1, note.Times),
            };
            if (notes.Count > 0 && SameDecision(notes[^1], cleaned))
            {
                notes[^1] = notes[^1] with { Times = notes[^1].Times + cleaned.Times };
                return;
            }
            if (cleaned.Action == KeepGoingAction)
                notes.RemoveAll(kept => kept.Action == KeepGoingAction);
            notes.Add(cleaned);
            while (notes.Count(kept => kept.Action != KeepGoingAction) > mostRemembered)
                notes.RemoveAt(0);
        }

        private static bool SameDecision(DecisionNote earlier, DecisionNote later)
        {
            return earlier.Action == later.Action && earlier.Result == later.Result && earlier.Ending == later.Ending;
        }

        public void AddSaved(IEnumerable<DecisionNote> saved)
        {
            foreach (DecisionNote note in saved)
                Add(note.Ending == JobEnding.StillRunning ? note with { Ending = JobEnding.NotKnownAfterLoad } : note);
        }

        public void EndRunning(string ending)
        {
            for (int index = 0; index < notes.Count; index++)
            {
                if (notes[index].Ending == JobEnding.StillRunning)
                    notes[index] = notes[index] with { Ending = ending };
            }
        }
    }
}
