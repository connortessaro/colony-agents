using System.Linq;
using AgentBridge.Core;
using RimWorld;
using Verse;

namespace AgentBridge.Game
{
    public static class PawnLookup
    {
        public static bool Matches(Pawn pawn, string idOrName)
        {
            return PawnNames.Matches(idOrName, Readers.PawnId(pawn), pawn.LabelShort, pawn.Name?.ToStringShort, pawn.Name?.ToStringFull);
        }

        public static Pawn? Colonist(string idOrName)
        {
            return PawnsFinder.AllMaps_FreeColonists.FirstOrDefault(pawn => Matches(pawn, idOrName));
        }

        public static Pawn? OnMap(Map map, string idOrName)
        {
            return map.mapPawns.AllPawnsSpawned.FirstOrDefault(pawn => Matches(pawn, idOrName));
        }

        public static Refusal NoColonist(string idOrName)
        {
            string colonists = string.Join(", ", PawnsFinder.AllMaps_FreeColonists.Select(pawn => pawn.LabelShort + " (" + Readers.PawnId(pawn) + ")"));
            return new Refusal(RefusalCode.NotFound, "No free colonist has the id or name " + idOrName + ".", "Colonists: " + colonists + ".");
        }

        public static Refusal NoPawnOnMap(string idOrName)
        {
            return new Refusal(RefusalCode.NotFound, "No pawn on the map has the id or name " + idOrName + ".", "Call map_grid or snapshot and read the ids.");
        }
    }
}
