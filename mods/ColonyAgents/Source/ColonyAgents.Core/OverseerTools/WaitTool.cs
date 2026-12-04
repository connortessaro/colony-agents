namespace ColonyAgents.Core
{
    public sealed record Wait : ColonistAction
    {
        public override string Line => "wait";
        public override bool StartsJob => false;
    }

    public static class WaitTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "wait",
            "Give no new orders now; the colony goes on as it is.",
            new ToolParameter[0],
            arguments => new Made(new Wait()));
    }
}
