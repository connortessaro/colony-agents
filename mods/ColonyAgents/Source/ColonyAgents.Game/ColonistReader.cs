using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class ColonistReader
    {
        private static readonly FieldInfo? MindsField = typeof(MindsComponent).GetField("minds", BindingFlags.NonPublic | BindingFlags.Instance);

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
                OtherColonists = OtherColonistsOnTheMap(pawn),
                Gear = BodyReader.Gear(pawn),
                InSight = SightReader.InSight(pawn),
                Colony = ColonyReader.Read(pawn),
                Drafted = pawn.Drafted,
            };
        }

        private static IReadOnlyList<OtherColonist> OtherColonistsOnTheMap(Pawn pawn)
        {
            if (pawn.MapHeld == null)
                return Array.Empty<OtherColonist>();
            Dictionary<int, Mind> minds = MindsByPawnId();
            return pawn.MapHeld.mapPawns.FreeColonists
                .Where(other => other != pawn)
                .Select(other => new OtherColonist(other.Name.ToStringShort, other.Position.x, other.Position.z, JobReport(other))
                {
                    MoodPercent = other.needs?.mood != null ? Percent(other.needs.mood.CurLevelPercentage) : null,
                    FoodPercent = other.needs?.food != null ? Percent(other.needs.food.CurLevelPercentage) : null,
                    HealthPercent = BodyReader.HealthPercent(other),
                    Bleeding = other.health.hediffSet.BleedRateTotal > 0f,
                    NeedsTending = other.health.HasHediffsNeedingTend(),
                    Drafted = other.Drafted,
                    Downed = other.Downed,
                    WorkPriorities = WorkSettings.Priorities(other),
                    PlanNote = minds.TryGetValue(other.thingIDNumber, out Mind? mind) ? mind.PlanNote : "",
                })
                .ToList();
        }

        private static Dictionary<int, Mind> MindsByPawnId()
        {
            MindsComponent? component = Current.Game?.GetComponent<MindsComponent>();
            if (component == null || MindsField?.GetValue(component) is not Dictionary<int, Mind> minds)
                return new Dictionary<int, Mind>();
            return minds;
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
