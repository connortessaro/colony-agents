using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public sealed class RotatedBuildDesignator : Designator_Build
    {
        public RotatedBuildDesignator(BuildableDef def, Rot4 rotation) : base(def)
        {
            placingRot = rotation;
        }
    }
}
