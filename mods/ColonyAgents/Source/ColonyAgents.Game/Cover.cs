using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class Cover
    {
        public static Thing? NearestHostile(Map map, IntVec3 cell)
        {
            return Defense.ActiveHostiles(map).OrderBy(hostile => hostile.Position.DistanceToSquared(cell)).FirstOrDefault();
        }

        public static IReadOnlyList<CoverSpot> SpotsNear(Map map, IntVec3 asked, Thing hostile, IReadOnlyCollection<Pawn> movers)
        {
            return CoverRules.Spots((x, z) => GroundAt(map, new IntVec3(x, 0, z), movers), asked.x, asked.z, hostile.Position.x, hostile.Position.z);
        }

        public static CoverSpot? FirstReachable(IReadOnlyList<CoverSpot> spots, Pawn pawn, HashSet<IntVec3> taken)
        {
            return spots.FirstOrDefault(spot => !taken.Contains(Cell(spot)) && pawn.CanReach(Cell(spot), PathEndMode.OnCell, Danger.Deadly));
        }

        public static IntVec3 Cell(CoverSpot spot)
        {
            return new IntVec3(spot.X, 0, spot.Z);
        }

        private static GroundCell? GroundAt(Map map, IntVec3 cell, IReadOnlyCollection<Pawn> movers)
        {
            if (!cell.InBounds(map))
                return null;
            Thing? cover = cell.GetCover(map);
            int blockPercent = cover == null ? 0 : (int)Math.Round(cover.BaseBlockChance() * 100f);
            Pawn? standing = cell.GetFirstPawn(map);
            bool standable = cell.Standable(map) && !cell.Fogged(map) && (standing == null || movers.Contains(standing));
            return new GroundCell(standable, cover?.LabelNoCount ?? "", blockPercent);
        }
    }
}
