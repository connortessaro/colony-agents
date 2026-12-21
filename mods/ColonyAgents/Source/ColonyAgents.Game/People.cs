using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public static class People
    {
        public static Person Of(Pawn pawn)
        {
            return new Person(pawn.thingIDNumber, pawn.Name.ToStringShort, pawn.LabelNoCount.StripTags());
        }
    }
}
