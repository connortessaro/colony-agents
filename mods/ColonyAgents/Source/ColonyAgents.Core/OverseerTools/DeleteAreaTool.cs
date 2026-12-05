namespace ColonyAgents.Core
{
    public sealed record DeleteArea(string Area) : ColonistAction
    {
        public override string Line => "delete_area " + Area;
        public override bool StartsJob => false;
    }

    public static class DeleteAreaTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "delete_area",
            "Delete an allowed area listed under Areas, but not Home. Colonists kept to it may go anywhere again.",
            new[]
            {
                new ToolParameter("area", "string", "The area's name, as listed under Areas"),
            },
            Make)
        {
            TextHelp = "delete_area needs an area: delete_area <area>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("area", out string area))
                return new WrongArguments("needs an area name");
            return new Made(new DeleteArea(area));
        }
    }
}
