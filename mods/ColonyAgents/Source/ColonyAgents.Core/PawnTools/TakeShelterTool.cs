namespace ColonyAgents.Core
{
    public sealed record TakeShelter : ColonistAction
    {
        public override string Line => "take_shelter";
        public override bool StartsJob => true;
    }

    public static class TakeShelterTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "take_shelter",
            "Walk to the nearest cell in a roofed room, out of the open. If drafted, you stay there.",
            new ToolParameter[0],
            arguments => new Made(new TakeShelter()));
    }
}
