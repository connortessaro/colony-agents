using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public sealed record ColonyState(int Tick, int UsableMeals, int Medicine, int Silver, int Wood, int Steel, int GrowingCells, int CropsSown)
    {
        public StatusView Overseer { get; init; } = new StatusView(StatusKind.Off, 0, "");

        public string JsonText()
        {
            var state = new JsonObject
            {
                ["tick"] = Tick,
                ["usableMeals"] = UsableMeals,
                ["medicine"] = Medicine,
                ["silver"] = Silver,
                ["wood"] = Wood,
                ["steel"] = Steel,
                ["growingCells"] = GrowingCells,
                ["cropsSown"] = CropsSown,
                ["overseerStatus"] = Overseer.Kind.ToString().ToLowerInvariant(),
                ["overseerStopReason"] = Overseer.Reason,
            };
            return state.ToJsonString();
        }
    }
}
