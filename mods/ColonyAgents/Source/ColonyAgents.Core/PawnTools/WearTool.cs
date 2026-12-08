namespace ColonyAgents.Core
{
    public sealed record Wear(string Label) : ColonistAction
    {
        public override string Line => "wear " + Label;
        public override bool StartsJob => true;
    }

    public static class WearTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "wear",
            "Walk to a piece of clothing or armor on the map that you have seen and put it on; anything worn in the same place is taken off.",
            new[] { new ToolParameter("label", "string", "The clothing label, exactly as written in the text") },
            Make)
        {
            TextHelp = "wear needs an item label: wear <label>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("label", out string label))
                return new WrongArguments("needs a label");
            return new Made(new Wear(label));
        }
    }
}
