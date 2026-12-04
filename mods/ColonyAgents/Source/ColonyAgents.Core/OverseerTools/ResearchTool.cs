namespace ColonyAgents.Core
{
    public sealed record StartResearch(string Project) : ColonistAction
    {
        public override string Line => "research " + Project;
        public override bool StartsJob => false;
    }

    public static class ResearchTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "research",
            "Set the colony's current research project, one listed under Research as able to start now. Colonists with Research work study it at a research bench; finishing it unlocks the buildings listed with it.",
            new[]
            {
                new ToolParameter("project", "string", "The research project's label, as listed under Research"),
            },
            Make)
        {
            TextHelp = "research needs a project: research <project>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("project", out string project))
                return new WrongArguments("needs project, the research project's label");
            return new Made(new StartResearch(project));
        }
    }
}
