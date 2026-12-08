using Verse.AI;

namespace ColonyAgents.Game
{
    public abstract record JobPlan;

    public sealed record JobReady(Job Job, string Description) : JobPlan;

    public sealed record JobRefused(string Reason) : JobPlan;
}
