using System.Collections.Generic;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class Moving
    {
        public static ActionResult Move(Map map, List<Pawn> colonists, MoveColonist order, HashSet<int> drafted)
        {
            Pawn? pawn = Colonists.Named(colonists, order.Colonist);
            if (pawn == null)
                return Colonists.NoneNamed(colonists, order.Colonist);
            string name = pawn.Name.ToStringShort;
            string? cannot = MoveRules.WhyCannotMove(Defense.Read(pawn));
            if (cannot != null)
                return new Refused(cannot);
            var asked = new IntVec3(order.CellX, 0, order.CellZ);
            if (!asked.InBounds(map))
                return new Refused(DefendRules.OutsideMap(order.CellX, order.CellZ, map.Size.x, map.Size.z));
            IntVec3 gathering = Defense.StandableCellNear(map, asked);
            if (!gathering.IsValid)
                return new Refused(DefendRules.NowhereToStand(order.CellX, order.CellZ));
            if (!pawn.CanReach(gathering, PathEndMode.OnCell, Danger.Deadly))
                return new Refused(name + " cannot reach (" + order.CellX + "," + order.CellZ + ")");

            Thing? hostile = Cover.NearestHostile(map, asked);
            CoverSpot? spot = hostile == null ? null : Cover.FirstReachable(Cover.SpotsNear(map, asked, hostile, new[] { pawn }), pawn, new HashSet<IntVec3>());
            if (!pawn.Drafted)
                pawn.drafter!.Drafted = true;
            drafted.Add(pawn.thingIDNumber);
            IntVec3 destination = spot != null ? Cover.Cell(spot) : RCellFinder.BestOrderedGotoDestNear(gathering, pawn);
            if (destination != pawn.Position && !pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, destination), JobTag.Misc))
                return Arming.GameDidNotStartIt(pawn);
            var placement = new Placement(name, destination.x, destination.z, spot?.Cover ?? "", spot?.BlockPercent ?? 0);
            return MoveRules.Moved(placement, order.CellX, order.CellZ, hostile != null);
        }

        public static ActionResult StandDownOne(List<Pawn> colonists, string asked, HashSet<int> drafted)
        {
            Pawn? pawn = Colonists.Named(colonists, asked);
            if (pawn == null)
                return Colonists.NoneNamed(colonists, asked);
            string name = pawn.Name.ToStringShort;
            drafted.Remove(pawn.thingIDNumber);
            if (!pawn.Drafted)
                return MoveRules.NotDrafted(name);
            pawn.drafter.Drafted = false;
            return MoveRules.Undrafted(name);
        }
    }
}
