using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public sealed record ColonyState(int Tick, int UsableMeals, int Medicine, int Silver, int Wood, int Steel, int GrowingCells, int CropsSown)
    {
        public string MindsStoppedBecause { get; init; } = "";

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
                ["mindsStoppedBecause"] = MindsStoppedBecause,
            };
            return state.ToJsonString();
        }
    }
}
