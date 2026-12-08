using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public class JobGiver_AgentChoice : ThinkNode_JobGiver
    {
        protected override Job? TryGiveJob(Pawn pawn)
        {
            return Current.Game.GetComponent<MindsComponent>().TakePendingJob(pawn);
        }
    }
}
