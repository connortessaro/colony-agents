namespace ColonyAgents.Core
{
    public sealed record Rest : ColonistAction
    {
        public override string Line => "rest";
        public override bool StartsJob => true;
    }

    public static class RestTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "rest",
            "Go to bed, or lie down on the ground.",
            new ToolParameter[0],
            arguments => new Made(new Rest()));
    }
}
