namespace ColonyAgents.Core
{
    public sealed record Flee : ColonistAction
    {
        public override string Line => "flee";
        public override bool StartsJob => true;
    }

    public static class FleeTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "flee",
            "Run away from the hostile creatures you can see.",
            new ToolParameter[0],
            arguments => new Made(new Flee()));
    }
}
