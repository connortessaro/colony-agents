using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public sealed record ColonistCondition(string Name, bool Downed, bool Drafted, string MentalState, int UntendedWounds);

    public sealed record ColonyState(int Tick, int UsableMeals, int Medicine, int Silver, int Wood, int Steel, int GrowingCells, int CropsSown)
    {
        public string MindsStoppedBecause { get; init; } = "";
        public int ActiveThreats { get; init; }
        public int BurningCells { get; init; }
        public IReadOnlyList<ColonistCondition> Colonists { get; init; } = new List<ColonistCondition>();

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
                ["activeThreats"] = ActiveThreats,
                ["burningCells"] = BurningCells,
                ["colonists"] = new JsonArray(Colonists.Select(ConditionJson).ToArray()),
            };
            return state.ToJsonString();
        }

        private static JsonNode ConditionJson(ColonistCondition condition)
        {
            return new JsonObject
            {
                ["name"] = condition.Name,
                ["downed"] = condition.Downed,
                ["drafted"] = condition.Drafted,
                ["mentalState"] = condition.MentalState,
                ["untendedWounds"] = condition.UntendedWounds,
            };
        }
    }
}
