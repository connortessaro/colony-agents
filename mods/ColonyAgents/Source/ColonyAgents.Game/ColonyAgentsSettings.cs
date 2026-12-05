using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public class ColonyAgentsSettings : ModSettings
    {
        public bool OverseerPlays;
        public bool PawnMindsPlay;
        public int MostCallsPerDay = CallsPerDay.DefaultMostCallsPerDay;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref OverseerPlays, "overseerPlays", false);
            Scribe_Values.Look(ref PawnMindsPlay, "pawnMindsPlay", false);
            Scribe_Values.Look(ref MostCallsPerDay, "mostCallsPerDay", CallsPerDay.DefaultMostCallsPerDay);
        }
    }
}
