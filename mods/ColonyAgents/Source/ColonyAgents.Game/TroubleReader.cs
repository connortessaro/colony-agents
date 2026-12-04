using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class TroubleReader
    {
        public static TroubleFacts Read(Map map, int hostiles)
        {
            return new TroubleFacts(hostiles, map.mapPawns.FreeColonistsSpawned.Select(Colonist).ToList())
            {
                HomeFires = map.listerThings.ThingsOfDef(ThingDefOf.Fire)
                    .Where(fire => map.areaManager.Home[fire.Position])
                    .Select(fire => new FireCell(fire.Position.x, fire.Position.z))
                    .ToList(),
            };
        }

        private static ColonistTroubleFacts Colonist(Pawn pawn)
        {
            MentalBreaker? breaker = pawn.needs?.mood == null ? null : pawn.mindState?.mentalBreaker;
            return new ColonistTroubleFacts(pawn.thingIDNumber, pawn.Name.ToStringShort)
            {
                Downed = pawn.Downed,
                Starving = (pawn.needs?.food?.Starving ?? false) || pawn.health.hediffSet.HasHediff(HediffDefOf.Malnutrition),
                MentalBreak = pawn.InMentalState && pawn.MentalStateDef != MentalStateDefOf.SocialFighting ? pawn.MentalStateDef.label : "",
                Mood = breaker?.CurMood ?? 1,
                MinorBreakThreshold = breaker?.BreakThresholdMinor ?? 0,
            };
        }
    }
}
