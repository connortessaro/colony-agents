using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class Firefighting
    {
        public static JobPlan Fight(Pawn pawn, FightFire order)
        {
            Map map = pawn.Map;
            var asked = new IntVec3(order.CellX, 0, order.CellZ);
            List<Fire> fires = GroundFires(map).OrderBy(fire => fire.Position.DistanceToSquared(asked)).ToList();
            Fire? start = fires.FirstOrDefault(fire => fire.Position.InHorDistOf(asked, FireRules.SearchCells));
            List<Fire> around = start == null ? new List<Fire>() : start.Position.GetFiresNearCell(map).ToList();
            FireSearch search = start == null
                ? new NoFireNear(order.CellX, order.CellZ, fires.Count == 0 ? null : CellOf(fires[0]))
                : new FireFound(order.CellX, order.CellZ, new FireStart(CellOf(start), around.Count)
                {
                    Reachable = pawn.CanReach(start, PathEndMode.ClosestTouch, Danger.Deadly),
                    OutsideYourAllowedArea = start.Position.InAllowedArea(pawn) ? null : pawn.playerSettings?.EffectiveAreaRestrictionInPawnCurrentMap?.Label,
                });
            string? refusal = FireRules.Refusal(search, ReadFirefighter(pawn));
            if (refusal != null)
                return new JobRefused(refusal);
            Job job = JobMaker.MakeJob(JobDefOf.ExtinguishFiresNearby);
            foreach (Fire fire in around)
                job.AddQueuedTarget(TargetIndex.A, fire);
            return new JobReady(job, FireRules.Fighting(((FireFound)search).Start));
        }

        public static IEnumerable<Fire> GroundFires(Map map)
        {
            return map.listerThings.ThingsOfDef(ThingDefOf.Fire).OfType<Fire>().Where(fire => fire.parent == null);
        }

        public static List<Fire> NearTheColony(Map map)
        {
            return GroundFires(map)
                .Where(fire => !fire.Position.Fogged(map) && (map.areaManager.Home[fire.Position] || NearAColonyBuilding(map, fire.Position)))
                .ToList();
        }

        private static bool NearAColonyBuilding(Map map, IntVec3 cell)
        {
            return GenRadial.RadialCellsAround(cell, FireRules.CellsFromAColonyBuildingThatCount, useCenter: true)
                .Any(near => near.InBounds(map) && near.GetFirstBuilding(map)?.Faction == Faction.OfPlayer);
        }

        public static FireCell CellOf(Fire fire)
        {
            return new FireCell(fire.Position.x, fire.Position.z);
        }

        private static FirefighterFacts ReadFirefighter(Pawn pawn)
        {
            return new FirefighterFacts
            {
                CanManipulate = pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation),
                FirefightingDisabled = pawn.WorkTypeIsDisabled(WorkTypeDefOf.Firefighter),
            };
        }
    }
}
