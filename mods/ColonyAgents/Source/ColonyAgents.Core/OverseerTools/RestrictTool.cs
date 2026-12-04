namespace ColonyAgents.Core
{
    public sealed record RestrictColonist(string Colonist, string Area) : ColonistAction
    {
        public override string Line => "restrict " + Colonist + " " + Area;
        public override bool StartsJob => false;
    }

    public static class RestrictTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "restrict",
            "Keep a colonist, or all colonists, inside an area listed under Areas: they take no job outside it. Area anywhere lifts the restriction. Drafted defenders still go where defend sends them.",
            new[]
            {
                new ToolParameter("colonist", "string", "The colonist's name, or all"),
                new ToolParameter("area", "string", "The area's name, as listed under Areas, or anywhere"),
            },
            Make)
        {
            TextHelp = "restrict needs a colonist or all and an area: restrict <colonist> <area|anywhere>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("colonist", out string colonist) || !arguments.TryText("area", out string area))
                return new WrongArguments("needs a colonist or all, and an area name or anywhere");
            return new Made(new RestrictColonist(colonist, area));
        }
    }
}
