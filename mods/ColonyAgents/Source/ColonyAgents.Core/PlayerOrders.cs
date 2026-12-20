using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record PlayerOrderNote(int JobId, string Description, string Ending);

    public sealed class PlayerOrders
    {
        public const int MostRemembered = 3;
        public const int MostDescriptionCharacters = 200;

        private readonly List<PlayerOrderNote> notes = new List<PlayerOrderNote>();

        public IReadOnlyList<PlayerOrderNote> Notes => notes;

        public bool Knows(int jobId)
        {
            return notes.Any(note => note.JobId == jobId);
        }

        public void Add(int jobId, string description)
        {
            Remember(new PlayerOrderNote(jobId, description, JobEnding.StillRunning));
        }

        public void End(int jobId, string ending)
        {
            int index = notes.FindIndex(note => note.JobId == jobId);
            if (index >= 0)
                notes[index] = notes[index] with { Ending = ending };
        }

        public void AddSaved(IEnumerable<PlayerOrderNote> saved)
        {
            foreach (PlayerOrderNote note in saved)
                Remember(note.Ending == JobEnding.StillRunning ? note with { Ending = JobEnding.NotKnownAfterLoad } : note);
        }

        private void Remember(PlayerOrderNote note)
        {
            if (Knows(note.JobId))
                return;
            notes.Add(note with { Description = SafeText.Cap(SafeText.WithoutInvalidXml(note.Description), MostDescriptionCharacters) });
            while (notes.Count > MostRemembered)
                notes.RemoveAt(0);
        }

        public static string Refusal(string orderDescription)
        {
            return "you are following the player's order (" + orderDescription + "), and a player order runs until it ends";
        }
    }
}
