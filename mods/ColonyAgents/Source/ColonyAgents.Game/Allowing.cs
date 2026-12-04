using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Allowing
    {
        public static void AllowEverything()
        {
            foreach (Map map in Find.Maps)
            {
                if (!map.IsPlayerHome)
                    continue;
                foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver))
                {
                    if (thing.IsForbidden(Faction.OfPlayer))
                        thing.SetForbidden(false, false);
                }
            }
        }

        public static ActionResult Allow(Pawn pawn, Allow allow)
        {
            if (Hands.CannotActNow(pawn) is JobRefused cannotAct)
                return new Refused(cannotAct.Reason);
            string label = NameMatching.WithoutCellAndStackCount(allow.Label);
            List<Thing> named = pawn.Map.listerThings.ThingsInGroup(ThingRequestGroup.Everything)
                .Where(thing => thing.def.category == ThingCategory.Item && Hands.LabelMatches(thing, allow.Label))
                .OrderBy(thing => thing.Position.DistanceToSquared(pawn.Position))
                .ToList();
            if (named.Count == 0)
                return new Refused(AllowRules.NoItemOnTheMap(label));
            List<Thing> forbidden = named.Where(IsMarkedForbidden).ToList();
            if (forbidden.Count == 0)
                return new Refused(AllowRules.NoneForbidden(label));
            foreach (Thing thing in forbidden)
                thing.SetForbidden(false, false);
            return new Done(AllowRules.Allowed(label, forbidden[0].stackCount));
        }

        private static bool IsMarkedForbidden(Thing thing)
        {
            return thing.IsForbidden(Faction.OfPlayer);
        }
    }
}
