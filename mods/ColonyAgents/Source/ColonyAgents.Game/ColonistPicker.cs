using System.Linq;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class ColonistPicker
    {
        public static Pawn? Pick()
        {
            if (Find.Selector.SingleSelectedThing is Pawn selected && selected.IsColonist)
                return selected;
            return Find.CurrentMap?.mapPawns.FreeColonists.FirstOrDefault();
        }
    }
}
