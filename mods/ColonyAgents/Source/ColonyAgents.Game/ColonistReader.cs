using System;
using System.Collections.Generic;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class ColonistReader
    {
        public static ColonistFacts Read(Pawn pawn)
        {
            var needs = new List<NeedReading>();
            foreach (Need need in pawn.needs.AllNeeds)
                needs.Add(new NeedReading(need.LabelCap.ToString(), Percent(need.CurLevelPercentage))
                {
                    BreakThresholds = need is Need_Mood ? BreakThresholds(pawn) : null,
                });
            return new ColonistFacts(
                pawn.Name.ToStringShort,
                pawn.ageTracker.AgeBiologicalYears,
                pawn.Position.x,
                pawn.Position.z,
                JobReport(pawn),
                needs)
            {
                Backstories = BodyReader.Backstories(pawn),
                Traits = BodyReader.Traits(pawn),
                HealthPercent = BodyReader.HealthPercent(pawn),
                Conditions = BodyReader.Conditions(pawn),
                ImpairedCapacities = BodyReader.ImpairedCapacities(pawn),
                Thoughts = MindReader.Thoughts(pawn),
                Skills = BodyReader.Skills(pawn),
                Relationships = MindReader.Relationships(pawn),
                Gear = BodyReader.Gear(pawn),
                InSight = SightReader.InSight(pawn),
                Colony = ColonyReader.Read(pawn),
                Drafted = pawn.Drafted,
            };
        }

        public static string JobReport(Pawn pawn)
        {
            return pawn.CurJob != null && pawn.jobs.curDriver != null ? pawn.jobs.curDriver.GetReport() : "doing nothing";
        }

        private static MoodBreakThresholds? BreakThresholds(Pawn pawn)
        {
            MentalBreaker? breaker = pawn.mindState?.mentalBreaker;
            if (breaker == null)
                return null;
            return new MoodBreakThresholds(Percent(breaker.BreakThresholdMinor), Percent(breaker.BreakThresholdMajor), Percent(breaker.BreakThresholdExtreme));
        }

        private static int Percent(float fraction)
        {
            return (int)Math.Round(fraction * 100f, MidpointRounding.AwayFromZero);
        }
    }
}
