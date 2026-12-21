using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class ColonistReader
    {
        public static ColonistFacts Read(Pawn pawn, WakeFacts? factsWhenILastLooked)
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
                Comfort = Comfort(pawn),
                Standing = Standing(pawn),
                InSight = SightReader.InSight(pawn),
                Colony = ColonyReader.TimeAndWeather(pawn),
                Drafted = pawn.Drafted,
                HoldsRangedWeapon = pawn.equipment?.Primary?.def.IsRangedWeapon == true,
                WorkPriorities = WorkSettings.Priorities(pawn),
                Schedule = Timetables.Read(pawn),
                ColonyNeeds = pawn.MapHeld != null ? ColonyNeedsReader.Read(pawn.MapHeld) with { FiresNearTheColonyWhenILastLooked = factsWhenILastLooked?.FiresNearTheColony ?? 0 } : null,
                ColonyView = pawn.MapHeld != null ? ColonyViewReader.Read(pawn.MapHeld, pawn.PositionHeld) : null,
                Research = pawn.MapHeld != null ? Researching.Read(pawn.MapHeld) : null,
            };
        }

        private static IReadOnlyList<OtherColonist> OtherColonistsOnTheMap(Pawn pawn)
        {
            if (pawn.MapHeld == null)
                return Array.Empty<OtherColonist>();
            MindsComponent? minds = Current.Game?.GetComponent<MindsComponent>();
            return pawn.MapHeld.mapPawns.FreeColonists
                .Where(other => other != pawn)
                .Select(other => new OtherColonist(other.Name.ToStringShort, other.Position.x, other.Position.z, JobReport(other))
                {
                    MoodPercent = other.needs?.mood != null ? Percent(other.needs.mood.CurLevelPercentage) : null,
                    FoodPercent = other.needs?.food != null ? Percent(other.needs.food.CurLevelPercentage) : null,
                    HealthPercent = BodyReader.HealthPercent(other),
                    Bleeding = other.health.hediffSet.BleedRateTotal > 0f,
                    Tending = TendingNeedOf(other),
                    Drafted = other.Drafted,
                    Downed = other.Downed,
                    ComfortableDownToCelsius = Comfort(other).MinCelsius,
                    WorkPriorities = WorkSettings.Priorities(other),
                    PlanNote = minds?.PlanNoteOf(other) ?? "",
                })
                .ToList();
        }

        private static TendingNeed TendingNeedOf(Pawn other)
        {
            if (!other.health.HasHediffsNeedingTend())
                return TendingNeed.None;
            return other.InBed() ? TendingNeed.InBed : TendingNeed.OutOfBed;
        }

        private static StandingPlace? Standing(Pawn pawn)
        {
            if (!pawn.Spawned)
                return null;
            Room? room = pawn.GetRoom();
            int celsius = ColonyReader.Celsius(pawn.AmbientTemperature);
            return room == null || room.UsesOutdoorTemperature ? new StandingOutdoors(celsius) : new StandingInRoom(celsius, room.CellCount);
        }

        private static ComfortRange Comfort(Pawn pawn)
        {
            FloatRange range = pawn.ComfortableTemperatureRange();
            return new ComfortRange(ColonyReader.Celsius(range.min), ColonyReader.Celsius(range.max));
        }

        public static string JobReport(Pawn pawn)
        {
            string report = pawn.CurJob?.jobGiver is JobGiver_JumpInWater
                ? JobReports.GoingToWater
                : pawn.CurJob != null && pawn.jobs.curDriver != null ? pawn.jobs.curDriver.GetReport() : "doing nothing";
            return JobReports.Doing(report, JobStateOf(pawn));
        }

        private static JobState JobStateOf(Pawn pawn)
        {
            if (pawn.IsBurning())
                return JobState.OnFire;
            return WandersIdly(pawn) ? JobState.Idle : JobState.Busy;
        }

        private static bool WandersIdly(Pawn pawn)
        {
            JobDef? job = pawn.CurJob?.def;
            return pawn.mindState.IsIdle && (job == null || job == JobDefOf.GotoWander || job == JobDefOf.Wait_Wander || job == JobDefOf.Wait);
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
