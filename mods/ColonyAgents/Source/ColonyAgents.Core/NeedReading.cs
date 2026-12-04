namespace ColonyAgents.Core
{
    public sealed record NeedReading(string Label, int Percent)
    {
        public MoodBreakThresholds? BreakThresholds { get; init; }
    }

    public sealed record MoodBreakThresholds(int MinorPercent, int MajorPercent, int ExtremePercent);
}
