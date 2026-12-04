namespace ColonyAgents.Core
{
    public sealed record StandDown : ColonistAction
    {
        public override string Line => "stand_down";
        public override bool StartsJob => false;
    }

    public static class StandDownTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "stand_down",
            "Undraft the colonists drafted by defend; they go back to their work.",
            new ToolParameter[0],
            arguments => new Made(new StandDown()));
    }
}
