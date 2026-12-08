namespace ColonyAgents.Core
{
    public sealed record Eat : ColonistAction
    {
        public override string Line => "eat";
        public override bool StartsJob => true;
    }

    public static class EatTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "eat",
            "Eat the best food you can reach.",
            new ToolParameter[0],
            arguments => new Made(new Eat()));
    }
}
