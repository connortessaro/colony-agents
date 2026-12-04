using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public class ColonyAgentsSettings : ModSettings
    {
        public bool AgentsPlay;
        public bool PersonalActionsOnly;
        public int MostCallsPerDay = CallsPerDay.DefaultMostCallsPerDay;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref AgentsPlay, "agentsPlay", false);
            Scribe_Values.Look(ref PersonalActionsOnly, "personalActionsOnly", false);
            Scribe_Values.Look(ref MostCallsPerDay, "mostCallsPerDay", CallsPerDay.DefaultMostCallsPerDay);
        }
    }
}
