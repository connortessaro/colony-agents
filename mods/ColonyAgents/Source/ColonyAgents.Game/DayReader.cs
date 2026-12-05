using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class DayReader
    {
        public static int LastThingId(Map map)
        {
            List<Thing> things = map.listerThings.AllThings;
            return things.Count == 0 ? 0 : things.Max(thing => thing.thingIDNumber);
        }

        public static List<BuiltCount> BuiltSince(Map map, int lastThingIdBefore)
        {
            return map.listerBuildings.allBuildingsColonist
                .Where(building => building.thingIDNumber > lastThingIdBefore && !(building is Frame) && !building.def.label.NullOrEmpty())
                .GroupBy(building => building.def.label)
                .Select(group => new BuiltCount(group.Key, group.Count()))
                .ToList();
        }

        public static List<string> ThreatLetters(int day)
        {
            return Find.Archive.ArchivablesListForReading
                .OfType<Letter>()
                .Where(letter => (letter.def == LetterDefOf.ThreatBig || letter.def == LetterDefOf.ThreatSmall) && CallsPerDay.DayNumber(letter.arrivalTick) == day)
                .Select(letter => letter.Label.Resolve().StripTags())
                .ToList();
        }
    }
}
