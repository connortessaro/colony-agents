namespace ColonyAgents.Core
{
    public sealed record Undraft : ColonistAction
    {
        public override string Line => "undraft";
        public override bool StartsJob => false;
    }

    public static class UndraftTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "undraft",
            "Stop being drafted. Your normal routine takes over again.",
            new ToolParameter[0],
            arguments => new Made(new Undraft()));
    }
}
