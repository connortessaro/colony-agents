using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class Defense
    {
        private const float StandableCellSearchRadius = 2.9f;

        public static List<Thing> ActiveHostiles(Map map)
        {
            return map.attackTargetsCache.TargetsHostileToColony
                .Where(target => GenHostility.IsActiveThreatToPlayer(target))
                .Select(target => target.Thing)
                .ToList();
        }

        public static IReadOnlyList<OverseenHostile> Overseen(Map map)
        {
            return ActiveHostiles(map).Select(Overseen).ToList();
        }

        public static List<Pawn> DraftedDefenders(Map map, HashSet<int> defenders)
        {
            List<Pawn> drafted = map.mapPawns.FreeColonistsSpawned
                .Where(pawn => defenders.Contains(pawn.thingIDNumber) && pawn.Drafted)
                .ToList();
            defenders.IntersectWith(drafted.Select(pawn => pawn.thingIDNumber));
            return drafted;
        }

        public static ActionResult Defend(Map map, List<Pawn> colonists, DefendCell order, HashSet<int> defenders)
        {
            if (ActiveHostiles(map).Count == 0)
                return new Refused(DefendRules.NoHostiles);
            var asked = new IntVec3(order.CellX, 0, order.CellZ);
            if (!asked.InBounds(map))
                return new Refused(DefendRules.OutsideMap(order.CellX, order.CellZ, map.Size.x, map.Size.z));
            IntVec3 gathering = CellFinder.StandableCellNear(asked, map, StandableCellSearchRadius);
            if (!gathering.IsValid)
                return new Refused(DefendRules.NowhereToStand(order.CellX, order.CellZ));

            List<DefenderFacts> facts = colonists.Select(Read).ToList();
            var cannotReach = new List<string>();
            for (int index = 0; index < colonists.Count; index++)
            {
                if (DefendRules.WhyNotFighting(facts[index]) != null)
                    continue;
                Pawn pawn = colonists[index];
                pawn.drafter!.Drafted = true;
                defenders.Add(pawn.thingIDNumber);
                if (!SendTo(pawn, gathering))
                    cannotReach.Add(facts[index].Name);
            }
            return DefendRules.Defended(order.CellX, order.CellZ, facts, cannotReach);
        }

        public static ActionResult StandDown(Map map, HashSet<int> defenders)
        {
            List<Pawn> drafted = DraftedDefenders(map, defenders);
            foreach (Pawn pawn in drafted)
                pawn.drafter.Drafted = false;
            defenders.Clear();
            return DefendRules.StoodDown(drafted.Select(pawn => pawn.Name.ToStringShort).ToList());
        }

        private static bool SendTo(Pawn pawn, IntVec3 gathering)
        {
            if (!pawn.CanReach(gathering, PathEndMode.OnCell, Danger.Deadly))
                return false;
            IntVec3 destination = RCellFinder.BestOrderedGotoDestNear(gathering, pawn);
            if (destination == pawn.Position)
                return true;
            return pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, destination), JobTag.Misc);
        }

        private static DefenderFacts Read(Pawn pawn)
        {
            return new DefenderFacts(
                pawn.Name.ToStringShort,
                CanDoViolence: !pawn.WorkTagIsDisabled(WorkTags.Violent),
                Downed: pawn.Downed,
                InMentalState: pawn.InMentalState,
                CanBeDrafted: pawn.drafter != null && pawn.drafter.ShowDraftGizmo);
        }

        private static OverseenHostile Overseen(Thing thing)
        {
            if (thing is Pawn pawn)
                return new OverseenHostile(pawn.KindLabel.CapitalizeFirst(), pawn.equipment?.Primary?.def.label ?? "", pawn.Position.x, pawn.Position.z);
            return new OverseenHostile(thing.LabelNoCount.CapitalizeFirst(), "", thing.Position.x, thing.Position.z);
        }
    }
}
