using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed class RecentDecisions
    {
        public const int MostRemembered = 5;
        public const int MostActionCharacters = 200;
        public const int MostResultCharacters = 300;

        private readonly List<DecisionNote> notes = new List<DecisionNote>();

        public IReadOnlyList<DecisionNote> Notes => notes;

        public void Add(DecisionNote note)
        {
            notes.Add(note with
            {
                Action = SafeText.Cap(SafeText.WithoutInvalidXml(note.Action), MostActionCharacters),
                Result = SafeText.Cap(SafeText.WithoutInvalidXml(note.Result), MostResultCharacters),
            });
            while (notes.Count > MostRemembered)
                notes.RemoveAt(0);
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
