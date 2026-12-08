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
            return map.mapPawns.FreeColonistsSpawned
                .Where(pawn => defenders.Contains(pawn.thingIDNumber) && pawn.Drafted)
                .ToList();
        }

        public static void ForgetUndrafted(Map map, HashSet<int> defenders)
        {
            defenders.IntersectWith(DraftedDefenders(map, defenders).Select(pawn => pawn.thingIDNumber));
        }

        public static ActionResult Defend(Map map, List<Pawn> colonists, DefendCell order, HashSet<int> defenders)
        {
            if (ActiveHostiles(map).Count == 0)
                return new Refused(DefendRules.NoHostiles);
            var asked = new IntVec3(order.CellX, 0, order.CellZ);
            if (!asked.InBounds(map))
                return new Refused(DefendRules.OutsideMap(order.CellX, order.CellZ, map.Size.x, map.Size.z));
            IntVec3 gathering = StandableCellNear(map, asked);
            if (!gathering.IsValid)
                return new Refused(DefendRules.NowhereToStand(order.CellX, order.CellZ));

            List<DefenderFacts> facts = colonists.Select(Read).ToList();
            List<Pawn> fighters = colonists
                .Where((pawn, index) => DefendRules.WhyNotFighting(facts[index]) == null)
                .OrderByDescending(pawn => Hands.Weapon(pawn)?.IsRanged == true)
                .ToList();
            Thing? hostile = Cover.NearestHostile(map, gathering);
            IReadOnlyList<CoverSpot> spots = hostile == null ? new List<CoverSpot>() : Cover.SpotsNear(map, gathering, hostile, fighters);
            var taken = new HashSet<IntVec3>();
            var placements = new List<Placement>();
            var cannotReach = new List<string>();
            foreach (Pawn pawn in fighters)
            {
                string name = pawn.Name.ToStringShort;
                pawn.drafter!.Drafted = true;
                defenders.Add(pawn.thingIDNumber);
                if (!pawn.CanReach(gathering, PathEndMode.OnCell, Danger.Deadly))
                {
                    cannotReach.Add(name);
                    continue;
                }
                CoverSpot? spot = Cover.FirstReachable(spots, pawn, taken);
                IntVec3 destination = spot != null ? Cover.Cell(spot) : RCellFinder.BestOrderedGotoDestNear(gathering, pawn);
                taken.Add(destination);
                if (destination != pawn.Position && !pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, destination), JobTag.Misc))
                {
                    cannotReach.Add(name);
                    continue;
                }
                placements.Add(new Placement(name, destination.x, destination.z, spot?.Cover ?? "", spot?.BlockPercent ?? 0));
            }
            return DefendRules.Defended(order.CellX, order.CellZ, facts, placements, cannotReach);
        }

        public static IntVec3 StandableCellNear(Map map, IntVec3 asked)
        {
            return CellFinder.StandableCellNear(asked, map, StandableCellSearchRadius);
        }

        public static ActionResult StandDown(Map map, HashSet<int> defenders)
        {
            List<Pawn> drafted = DraftedDefenders(map, defenders);
            foreach (Pawn pawn in drafted)
                pawn.drafter.Drafted = false;
            defenders.Clear();
            return DefendRules.StoodDown(drafted.Select(pawn => pawn.Name.ToStringShort).ToList());
        }

        public static DefenderFacts Read(Pawn pawn)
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
                return new OverseenHostile(pawn.KindLabel.CapitalizeFirst(), pawn.equipment?.Primary?.def.label ?? "", pawn.Position.x, pawn.Position.z) { Group = GroupName(thing, pawn.KindLabel) };
            return new OverseenHostile(thing.LabelNoCount.CapitalizeFirst(), "", thing.Position.x, thing.Position.z) { Group = GroupName(thing, thing.LabelNoCount) };
        }

        private static string GroupName(Thing thing, string label)
        {
            return thing.Faction != null ? thing.Faction.Name : label.CapitalizeFirst();
        }
    }
}
