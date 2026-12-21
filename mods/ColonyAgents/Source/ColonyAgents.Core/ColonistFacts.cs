using System;
using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record ComfortRange(int MinCelsius, int MaxCelsius);

    public abstract record StandingPlace(int Celsius);

    public sealed record StandingOutdoors(int Celsius) : StandingPlace(Celsius);

    public sealed record StandingInRoom(int Celsius, int Cells) : StandingPlace(Celsius);

    public enum JobState { Busy, Idle, OnFire }

    public static class JobReports
    {
        public const string GoingToWater = "going to water to put out the fire";

        public static string Doing(string report, JobState state)
        {
            switch (state)
            {
                case JobState.Busy: return report;
                case JobState.Idle: return report.TrimEnd('.') + " (idle)";
                case JobState.OnFire: return "on fire, " + report;
                default: throw new ArgumentOutOfRangeException(nameof(state), state, "unknown job state");
            }
        }
    }

    public sealed record ColonistFacts(string Name, int Age, int CellX, int CellZ, string CurrentJob, IReadOnlyList<NeedReading> Needs)
    {
        public IReadOnlyList<string> Backstories { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> Traits { get; init; } = Array.Empty<string>();
        public int HealthPercent { get; init; } = 100;
        public IReadOnlyList<ConditionReading> Conditions { get; init; } = Array.Empty<ConditionReading>();
        public IReadOnlyList<CapacityReading> ImpairedCapacities { get; init; } = Array.Empty<CapacityReading>();
        public IReadOnlyList<ThoughtReading> Thoughts { get; init; } = Array.Empty<ThoughtReading>();
        public IReadOnlyList<SkillReading> Skills { get; init; } = Array.Empty<SkillReading>();
        public IReadOnlyList<RelationReading> Relationships { get; init; } = Array.Empty<RelationReading>();
        public IReadOnlyList<OtherColonist> OtherColonists { get; init; } = Array.Empty<OtherColonist>();
        public IReadOnlyList<GearReading> Gear { get; init; } = Array.Empty<GearReading>();
        public ComfortRange? Comfort { get; init; }
        public StandingPlace? Standing { get; init; }
        public IReadOnlyList<SightedThing> InSight { get; init; } = Array.Empty<SightedThing>();
        public ColonyFacts Colony { get; init; } = new ColonyFacts();
        public bool Drafted { get; init; }
        public bool HoldsRangedWeapon { get; init; }
        public IReadOnlyList<WorkPriorityReading> WorkPriorities { get; init; } = Array.Empty<WorkPriorityReading>();
        public IReadOnlyList<ScheduleKind> Schedule { get; init; } = Array.Empty<ScheduleKind>();
        public ColonyNeeds? ColonyNeeds { get; init; }
        public ColonyView? ColonyView { get; init; }
        public ResearchFacts? Research { get; init; }
    }
}
