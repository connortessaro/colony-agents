using System;
using System.Collections.Generic;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class ColonistReader
    {
        public static ColonistFacts Read(Pawn pawn)
        {
            var needs = new List<NeedReading>();
            foreach (Need need in pawn.needs.AllNeeds)
                needs.Add(new NeedReading(need.LabelCap.ToString(), (int)Math.Round(need.CurLevelPercentage * 100f, MidpointRounding.AwayFromZero)));
            return new ColonistFacts(
                pawn.Name.ToStringShort,
                pawn.ageTracker.AgeBiologicalYears,
                pawn.Position.x,
                pawn.Position.z,
                pawn.CurJob != null && pawn.jobs.curDriver != null ? pawn.jobs.curDriver.GetReport() : "doing nothing",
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
    }
}
