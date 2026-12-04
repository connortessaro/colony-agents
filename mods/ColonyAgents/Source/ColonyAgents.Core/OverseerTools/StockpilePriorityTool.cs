namespace ColonyAgents.Core
{
    public sealed record SetStockpilePriority(string Stockpile, StockpilePriority Priority) : ColonistAction
    {
        public override string Line => "stockpile_priority " + StorageRules.Word(Priority) + " " + Stockpile;
        public override bool StartsJob => false;
    }

    public static class StockpilePriorityTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "stockpile_priority",
            "Set a stockpile's priority. Colonists haul to the highest-priority stockpile that accepts an item and has room, and move items up from lower ones.",
            new[]
            {
                new ToolParameter("priority", "string", "low, normal, preferred, important or critical"),
                new ToolParameter("stockpile", "string", "The stockpile label, as listed under Zones"),
            },
            Make)
        {
            TextHelp = "stockpile_priority needs a priority and a stockpile: stockpile_priority <low|normal|preferred|important|critical> <stockpile>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("stockpile", out string stockpile)
                || !arguments.TryText("priority", out string priorityWord) || !StorageRules.TryReadPriority(priorityWord, out StockpilePriority priority))
                return new WrongArguments("needs a stockpile and a priority: low, normal, preferred, important or critical");
            return new Made(new SetStockpilePriority(stockpile, priority));
        }
    }
}
