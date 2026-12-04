using Verse;

namespace ColonyAgents.Game
{
    public class ColonyAgentsSettings : ModSettings
    {
        public bool AgentsPlay;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref AgentsPlay, "agentsPlay", false);
        }
    }
}
