namespace ColonyAgents.Core
{
    public sealed record StartResearch(string Project) : ColonistAction
    {
        public override string Line => "start_research " + Project;
    }

    public static class StartResearchTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "start_research",
            "Make one research project the colony's current project, such as one listed under Research as able to start now. Colonists with Research work study it at a research bench, and finishing it unlocks the buildings listed with it. The colony studies one project at a time, so this replaces the current one. Your current job goes on.",
            new[]
            {
                new ToolParameter("project", "string", "The research project's label, as listed under Research"),
            },
            Make)
        {
            TextHelp = "start_research needs a project: start_research <project>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("project", out string project))
                return new WrongArguments("needs project, the research project's label");
            return new Made(new StartResearch(project));
        }
    }
}
