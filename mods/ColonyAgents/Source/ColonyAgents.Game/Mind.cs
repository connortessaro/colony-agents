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
        public int? JobOrderedByMindId;
        public int? HeldForPlayerOrderJobId;
        public readonly PlayerOrders PlayerOrders = new PlayerOrders();
        public readonly RecentDecisions Recent = new RecentDecisions();
        public string PlanNote = "";
        public string AboutMe = "";
        public readonly RecentThoughts Thoughts = new RecentThoughts();
        public readonly FailureMemory Failures = new FailureMemory();
        public readonly HeardWords Heard = new HeardWords();
        public readonly HeardWords HeardLately = new HeardWords();
        public readonly DecisionHistory Shown = new DecisionHistory();

        public void Hear(string speaker, string text)
        {
            Heard.Add(speaker, text);
            HeardLately.Add(speaker, text);
        }

        public void EndRunningJob(string ending)
        {
            Recent.EndRunning(ending);
            Shown.EndRunning(ending);
        }
    }
}
