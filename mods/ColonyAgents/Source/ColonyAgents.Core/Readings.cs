using System;
using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record ConditionReading(string Label, string BodyPart, string Severity, bool Bleeding, bool NeedsTending);

    public sealed record CapacityReading(string Label, int Percent);

    public sealed record SkillReading(string Name, int Level, string Passion, bool CannotDo);

    public sealed record ThoughtReading(string Label, int MoodOffset, int Count);

    public sealed record RelationReading(string OtherName, int Opinion, string Relationship)
    {
        public bool InColony { get; init; } = true;
        public IReadOnlyList<OpinionReason> Reasons { get; init; } = Array.Empty<OpinionReason>();
    }

    public sealed record OpinionReason(string Label, int Offset);

    public sealed record GearReading(string Where, string Label, int Count);

    public sealed record SightedThing(string Kind, string Label, int Count, int CellX, int CellZ)
    {
        public bool StoneChunk { get; init; }
        public string Job { get; init; } = "";
        public IReadOnlyList<ConditionReading> Wounds { get; init; } = Array.Empty<ConditionReading>();
        public bool IsWeapon { get; init; }
        public bool IsApparel { get; init; }
        public bool InStorage { get; init; }
    }

    public sealed record WorkPriorityReading(string WorkType, int Priority, bool CannotDo);
}
