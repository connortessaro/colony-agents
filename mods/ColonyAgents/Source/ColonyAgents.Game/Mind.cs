using System.Collections.Generic;
using ColonyAgents.Core;
using Verse.AI;

namespace ColonyAgents.Game
{
    public sealed class Mind
    {
        private const int MostDecisionsRemembered = 5;

        public bool InFlight;
        public int NextWakeTick;
        public long NextWakeRealMilliseconds;
        public int UnchangedStreak;
        public Job? PendingJob;
        public readonly List<DecisionNote> Recent = new List<DecisionNote>();

        public void Remember(DecisionNote note)
        {
            Recent.Add(note);
            while (Recent.Count > MostDecisionsRemembered)
                Recent.RemoveAt(0);
        }
    }
}
