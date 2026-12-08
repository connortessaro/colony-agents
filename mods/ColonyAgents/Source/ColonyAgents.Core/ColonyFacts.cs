using System;
using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record StockReading(string Label, int Count)
    {
        public bool StoneChunk { get; init; }
    }

    public sealed record MapThing(string Label, int CellX, int CellZ);

    public sealed record AnimalReading(string Label, int CellX, int CellZ, bool Predator, bool Manhunter, bool Sleeping);

    public sealed record ZoneReading(string Label, int CellCount, int CellX, int CellZ)
    {
        public int? FreeCells { get; init; }
        public StockpileReading? Stockpile { get; init; }
    }

    public sealed record BillReading(string Recipe, string Bench, string Progress);

    public sealed record BenchReading(string Label, int CellX, int CellZ, IReadOnlyList<string> Recipes);

    public sealed record WorkPriorityReading(string WorkType, int Priority, bool CannotDo);

    public sealed record ColonyFacts
    {
        public string Date { get; init; } = "";
        public int Hour { get; init; }
        public string Season { get; init; } = "";
        public int DaysSinceLanding { get; init; }
        public string Weather { get; init; } = "";
        public int OutdoorCelsius { get; init; }
        public IReadOnlyList<StockReading> Stock { get; init; } = Array.Empty<StockReading>();
        public IReadOnlyList<MapThing> Trees { get; init; } = Array.Empty<MapThing>();
        public IReadOnlyList<MapThing> WildPlants { get; init; } = Array.Empty<MapThing>();
        public IReadOnlyList<AnimalReading> WildAnimals { get; init; } = Array.Empty<AnimalReading>();
        public IReadOnlyList<MapThing> Buildings { get; init; } = Array.Empty<MapThing>();
        public IReadOnlyList<MapThing> Blueprints { get; init; } = Array.Empty<MapThing>();
        public IReadOnlyList<MapThing> Designations { get; init; } = Array.Empty<MapThing>();
        public IReadOnlyList<ZoneReading> Zones { get; init; } = Array.Empty<ZoneReading>();
        public IReadOnlyList<BenchReading> Benches { get; init; } = Array.Empty<BenchReading>();
        public IReadOnlyList<BillReading> Bills { get; init; } = Array.Empty<BillReading>();
        public bool NoGrowingZone { get; init; }
        public int StacksOutsideStorage { get; init; }
        public int MealsOutsideStorage { get; init; }
        public int ForbiddenStacks { get; init; }
        public int ForbiddenMeals { get; init; }
        public IReadOnlyList<string> Alerts { get; init; } = Array.Empty<string>();
    }
}
