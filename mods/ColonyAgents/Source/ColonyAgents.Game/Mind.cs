using ColonyAgents.Core;
using Verse.AI;

namespace ColonyAgents.Game
{
    public sealed class Mind
    {
        public int NextWakeTick;
        public long NextWakeRealMilliseconds;
        public long? LastEarlyWakeRealMilliseconds;
        public WakeFacts? FactsAtLastWake;
        public int UnchangedStreak;
        public bool FirstSettingsApplied;
        public Job? PendingJob;
        public readonly RecentDecisions Recent = new RecentDecisions();
        public string PlanNote = "";
        public string AboutMe = "";
        public readonly RecentThoughts Thoughts = new RecentThoughts();
        public readonly FailureMemory Failures = new FailureMemory();
        public readonly HeardWords Heard = new HeardWords();
    }
}
