namespace ColonyAgents.Core
{
    public sealed record ColonyFacts
    {
        public string Date { get; init; } = "";
        public int Hour { get; init; }
        public string Season { get; init; } = "";
        public int DaysSinceLanding { get; init; }
        public string Weather { get; init; } = "";
        public int OutdoorCelsius { get; init; }
        public SeasonOutlook? Seasons { get; init; }
    }
}
