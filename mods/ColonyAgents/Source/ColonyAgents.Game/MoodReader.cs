using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class MoodReader
    {
        public static MoodFacts Read(Map map, IReadOnlyList<Pawn> colonists)
        {
            List<ColonistMood> moods = colonists
                .Where(pawn => pawn.needs?.mood != null && pawn.mindState?.mentalBreaker != null)
                .Select(Colonist)
                .ToList();
            return new MoodFacts(moods, RecreationSources(map))
            {
                WaitingToInstall = Installing.Waiting(map).Select(Installing.Label).ToList(),
            };
        }

        private static ColonistMood Colonist(Pawn pawn)
        {
            MentalBreaker breaker = pawn.mindState.mentalBreaker;
            Need_Joy? joy = pawn.needs.joy;
            return new ColonistMood(pawn.Name.ToStringShort, breaker.CurMood, breaker.BreakThresholdMinor, breaker.BreakThresholdMajor, breaker.BreakThresholdExtreme)
            {
                Thoughts = MindReader.Thoughts(pawn),
                Recreation = joy?.CurLevel,
                BoredOf = joy == null
                    ? Array.Empty<string>()
                    : DefDatabase<JoyKindDef>.AllDefsListForReading.Where(kind => joy.tolerances.BoredOf(kind)).Select(kind => kind.label).ToList(),
            };
        }

        private static List<RecreationSource> RecreationSources(Map map)
        {
            return map.listerBuildings.allBuildingsColonist
                .Where(building => building.def.building?.joyKind != null)
                .Select(building => new RecreationSource(building.def.label, building.def.building.joyKind.label))
                .ToList();
        }
    }
}
