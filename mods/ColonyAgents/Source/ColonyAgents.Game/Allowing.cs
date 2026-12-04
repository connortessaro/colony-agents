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
    }
}
