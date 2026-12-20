using System;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class Positions
    {
        public static JobPlan TakeCover(Pawn pawn, TakeCoverAt order)
        {
            Map map = pawn.Map;
            if (StandableNear(pawn, order.CellX, order.CellZ, out IntVec3 standable) is JobRefused refused)
                return refused;
            Thing? hostile = NearestActiveHostile(map, standable);
            if (hostile == null)
                return new JobRefused(CoverRules.NoHostiles);
            CoverSpot? spot = CoverRules.Spots((x, z) => GroundAt(map, new IntVec3(x, 0, z), pawn), standable.x, standable.z, hostile.Position.x, hostile.Position.z)
                .FirstOrDefault(each => pawn.CanReach(new IntVec3(each.X, 0, each.Z), PathEndMode.OnCell, Danger.Deadly));
            IntVec3 destination = spot != null ? new IntVec3(spot.X, 0, spot.Z) : RCellFinder.BestOrderedGotoDestNear(standable, pawn);
            if (!destination.IsValid)
                return new JobRefused(CoverRules.NowhereToStand(order.CellX, order.CellZ));
            if (destination == pawn.Position)
                return new JobRefused(CoverRules.AlreadyThere(destination.x, destination.z));
            return new JobReady(JobMaker.MakeJob(JobDefOf.Goto, destination), CoverRules.TakingCover(destination.x, destination.z, spot, order.CellX, order.CellZ));
        }

        public static JobPlan Retreat(Pawn pawn, RetreatTo order)
        {
            if (StandableNear(pawn, order.CellX, order.CellZ, out IntVec3 standable) is JobRefused refused)
                return refused;
            IntVec3 destination = RCellFinder.BestOrderedGotoDestNear(standable, pawn);
            if (!destination.IsValid)
                return new JobRefused(CoverRules.NowhereToStand(order.CellX, order.CellZ));
            if (destination == pawn.Position)
                return new JobRefused(CoverRules.AlreadyThere(destination.x, destination.z));
            return new JobReady(JobMaker.MakeJob(JobDefOf.Goto, destination), CoverRules.Retreating(destination.x, destination.z));
        }

        private static JobPlan? StandableNear(Pawn pawn, int x, int z, out IntVec3 standable)
        {
            Map map = pawn.Map;
            var asked = new IntVec3(x, 0, z);
            standable = IntVec3.Invalid;
            if (!asked.InBounds(map))
                return new JobRefused(CoverRules.OutsideMap(x, z, map.Size.x, map.Size.z));
            standable = CellFinder.StandableCellNear(asked, map, CoverRules.StandableSearchCells - 0.1f);
            if (!standable.IsValid)
                return new JobRefused(CoverRules.NowhereToStand(x, z));
            if (!pawn.CanReach(standable, PathEndMode.OnCell, Danger.Deadly))
                return new JobRefused(CoverRules.CannotReach(x, z));
            return null;
        }

        private static Thing? NearestActiveHostile(Map map, IntVec3 cell)
        {
            return map.attackTargetsCache.TargetsHostileToColony
                .Where(target => GenHostility.IsActiveThreatToPlayer(target))
                .Select(target => target.Thing)
                .OrderBy(thing => thing.Position.DistanceToSquared(cell))
                .FirstOrDefault();
        }

        private static GroundCell? GroundAt(Map map, IntVec3 cell, Pawn mover)
        {
            if (!cell.InBounds(map))
                return null;
            Thing? cover = cell.GetCover(map);
            int blockPercent = cover == null ? 0 : (int)Math.Round(cover.BaseBlockChance() * 100f);
            Pawn? standing = cell.GetFirstPawn(map);
            bool standable = cell.Standable(map) && !cell.Fogged(map) && (standing == null || standing == mover);
            return new GroundCell(standable, cover?.LabelNoCount ?? "", blockPercent);
        }
    }
}
