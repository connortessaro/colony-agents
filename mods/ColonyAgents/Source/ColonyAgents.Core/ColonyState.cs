using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public sealed record ColonyState(int Tick, int Meals, int Medicine, int Silver, int Wood, int Steel, int GrowingCells, int CropsSown)
    {
        public string JsonText()
        {
            var state = new JsonObject
            {
                ["tick"] = Tick,
                ["meals"] = Meals,
                ["medicine"] = Medicine,
                ["silver"] = Silver,
                ["wood"] = Wood,
                ["steel"] = Steel,
                ["growingCells"] = GrowingCells,
                ["cropsSown"] = CropsSown,
            };
            return state.ToJsonString();
        }
    }
}
