namespace ColonyAgents.Core
{
    public sealed record ReleaseAnimal(string Label) : ColonistAction
    {
        public override string Line => "release_animal " + Label;
        public override bool StartsJob => false;
    }

    public static class ReleaseAnimalTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "release_animal",
            "Mark one colony animal, as listed under Colony animals, to release to the wild, so the colony no longer feeds it. Give its name, or its kind for one of that kind. A colonist with Handling work leads it off.",
            new[]
            {
                new ToolParameter("label", "string", "The animal's name, or its kind such as muffalo"),
            },
            Make)
        {
            TextHelp = "release_animal needs a colony animal's name or kind: release_animal <name or kind>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("label", out string label))
                return new WrongArguments("needs label, a colony animal's name or kind");
            return new Made(new ReleaseAnimal(label));
        }
    }
}
