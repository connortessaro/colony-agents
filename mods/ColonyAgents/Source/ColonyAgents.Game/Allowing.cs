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

        public static ActionResult Unforbid(Map map, Unforbid order)
        {
            List<Thing> forbidden = ForbiddenInSight(map);
            UnforbidPlan plan = UnforbidRules.Plan(order.What, forbidden.Select(Stack).ToList());
            if (plan is UnforbidRefused refused)
                return new Refused(refused.Reason);
            var these = (UnforbidThese)plan;
            foreach (int index in these.Indexes)
                forbidden[index].SetForbidden(false, false);
            return new Done(these.Done);
        }

        public static List<Thing> ForbiddenInSight(Map map)
        {
            return map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver)
                .Where(thing => thing.Spawned && !thing.Position.Fogged(map) && thing.IsForbidden(Faction.OfPlayer))
                .ToList();
        }

        public static bool IsMeal(Thing thing)
        {
            return thing.def.IsIngestible && thing.def.ingestible.IsMeal;
        }

        private static ForbiddenStack Stack(Thing thing)
        {
            ThingCategoryDef root = ThingCategoryNodeDatabase.RootNode.catDef;
            List<string> categories = (thing.def.thingCategories ?? new List<ThingCategoryDef>())
                .SelectMany(category => category.Parents.Prepend(category))
                .Where(category => category != root && !string.IsNullOrEmpty(category.label))
                .Select(category => category.label)
                .Distinct()
                .ToList();
            return new ForbiddenStack(thing.def.label ?? thing.def.defName, thing.stackCount, IsMeal(thing)) { Categories = categories };
        }
    }
}
