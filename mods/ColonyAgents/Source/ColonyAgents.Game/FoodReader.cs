using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class FoodReader
    {
        public static FoodSupply Supply(Map map)
        {
            return FoodSupply.Count(Stacks(map));
        }

        public static bool IsMeal(Thing thing)
        {
            return thing.def.IsIngestible && thing.def.ingestible.IsMeal;
        }

        private static IEnumerable<FoodStack> Stacks(Map map)
        {
            foreach (Thing food in map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver).Where(IsFood))
                yield return Stack(food, fogged: food.Position.Fogged(map), forbidden: food.IsForbidden(Faction.OfPlayer));
            foreach (Pawn colonist in map.mapPawns.FreeColonistsSpawned)
            {
                IEnumerable<Thing> heldThings = colonist.inventory.innerContainer.Concat(colonist.carryTracker.innerContainer);
                foreach (Thing food in heldThings.Where(IsFood))
                    yield return Stack(food, fogged: false, forbidden: false);
            }
        }

        private static bool IsFood(Thing thing)
        {
            return thing.def.CountAsResource && thing.def.IsNutritionGivingIngestible;
        }

        private static FoodStack Stack(Thing food, bool fogged, bool forbidden)
        {
            return new FoodStack(
                food.stackCount,
                food.GetStatValue(StatDefOf.Nutrition) * food.stackCount,
                IsMeal(food),
                food.def.ingestible.HumanEdible,
                fogged,
                forbidden,
                food.IsNotFresh());
        }
    }
}
