namespace ColonyAgents.Core
{
    public sealed record KeepGoing : ColonistAction
    {
        public override string Line => "keep going";
        public override bool StartsJob => false;
    }

    public static class KeepGoingTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "keep_going",
            "Do nothing new. Your normal routine continues.",
            new ToolParameter[0],
            arguments => new Made(new KeepGoing()))
        {
            AsksAboutMe = true,
        };
    }
}
