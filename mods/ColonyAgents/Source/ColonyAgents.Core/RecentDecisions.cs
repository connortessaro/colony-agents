using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed class RecentDecisions
    {
        public const int MostRemembered = 5;

        private readonly List<DecisionNote> notes = new List<DecisionNote>();

        public IReadOnlyList<DecisionNote> Notes => notes;

        public void Add(DecisionNote note)
        {
            notes.Add(note);
            while (notes.Count > MostRemembered)
                notes.RemoveAt(0);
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
