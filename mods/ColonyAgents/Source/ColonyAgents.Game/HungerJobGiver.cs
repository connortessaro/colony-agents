using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public sealed class HungerJobGiver : JobGiver_GetFood
    {
        public Job? Give(Pawn pawn)
        {
            return TryGiveJob(pawn);
        }
    }
}
