using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public class ColonyAgentsSettings : ModSettings
    {
        public bool AgentsPlay;
        public bool PersonalActionsOnly;
        public bool FilterToolsByWhatWorksNow;
        public int MostCallsPerDay = CallsPerDay.DefaultMostCallsPerDay;
        public bool OfferLookSoil;
        public bool OfferStartFarm;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref AgentsPlay, "agentsPlay", false);
            Scribe_Values.Look(ref PersonalActionsOnly, "personalActionsOnly", false);
            Scribe_Values.Look(ref FilterToolsByWhatWorksNow, "filterToolsByWhatWorksNow", false);
            Scribe_Values.Look(ref MostCallsPerDay, "mostCallsPerDay", CallsPerDay.DefaultMostCallsPerDay);
            Scribe_Values.Look(ref OfferLookSoil, "offerLookSoil", false);
            Scribe_Values.Look(ref OfferStartFarm, "offerStartFarm", false);
        }
    }
}
