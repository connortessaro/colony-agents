using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class WakeWatcher
    {
        public static void WakeEarlyIfSomethingHappened(Pawn pawn, Mind mind, bool callInFlight, int tick, long nowMilliseconds)
        {
            WakeFacts now = Read(pawn, mind);
            if (mind.FactsAtLastWake == null)
            {
                mind.FactsAtLastWake = now;
                return;
            }
            string? reason = PawnWakeReasons.Between(mind.FactsAtLastWake, now);
            if (reason == null || !PawnWakeReasons.MayWakeEarly(callInFlight, nowMilliseconds, mind.LastEarlyWakeRealMilliseconds))
                return;
            mind.LastEarlyWakeRealMilliseconds = nowMilliseconds;
            mind.NextWakeTick = tick;
            mind.NextWakeRealMilliseconds = nowMilliseconds;
            Log.Message("[ColonyAgents] " + pawn.Name.ToStringShort + " wakes early: " + reason);
        }

        public static WakeFacts Read(Pawn pawn, Mind mind)
        {
            List<Pawn> colonists = pawn.Map.mapPawns.FreeColonists;
            return new WakeFacts(
                HealthPercent: BodyReader.HealthPercent(pawn),
                HostilesInSight: HostilesInSight(pawn),
                ColonistsDowned: colonists.Count(colonist => colonist.Downed),
                ColonistDeaths: Find.StoryWatcher.statsRecord.colonistsKilled,
                ColonistsInMentalState: colonists.Count(colonist => colonist.InMentalState),
                WordsHeard: mind.Heard.Count,
                StrongThoughts: PawnWakeReasons.StrongThoughts(MindReader.Thoughts(pawn)))
            {
                FiresInSight = FiresInSight(pawn),
                FiresNearTheColony = Firefighting.NearTheColony(pawn.Map).Count,
            };
        }

        private static int FiresInSight(Pawn pawn)
        {
            Map map = pawn.Map;
            return Firefighting.GroundFires(map).Count(fire => fire.Position.InHorDistOf(pawn.Position, SightReader.SightRadiusInCells)
                && GenSight.LineOfSight(pawn.Position, fire.Position, map, true));
        }

        private static int HostilesInSight(Pawn pawn)
        {
            Map map = pawn.Map;
            return map.mapPawns.AllPawnsSpawned.Count(other => other.HostileTo(Faction.OfPlayer)
                && !other.Downed
                && other.Position.InHorDistOf(pawn.Position, SightReader.SightRadiusInCells)
                && GenSight.LineOfSight(pawn.Position, other.Position, map, true));
        }
    }
}
