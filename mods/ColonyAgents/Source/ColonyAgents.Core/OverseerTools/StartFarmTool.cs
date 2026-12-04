namespace ColonyAgents.Core
{
    public sealed record StartFarm : ColonistAction
    {
        public override string Line => "start_farm";
        public override bool StartsJob => false;
    }

    public static class StartFarmTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "start_farm",
            "Start the colony's farm: a growing zone of rice on the best fertile soil listed, and the colonist best at Plants gets Growing work first.",
            new ToolParameter[0],
            arguments => new Made(new StartFarm()));
    }
}
