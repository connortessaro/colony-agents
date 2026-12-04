namespace ColonyAgents.Core
{
    public sealed record DeleteZone(string Zone) : ColonistAction
    {
        public override string Line => "delete_zone " + Zone;
        public override bool StartsJob => false;
    }

    public static class DeleteZoneTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "delete_zone",
            "Delete a stockpile or growing zone. What lies or grows on it stays.",
            new[]
            {
                new ToolParameter("zone", "string", "The zone label, as listed under Zones"),
            },
            Make)
        {
            TextHelp = "delete_zone needs a zone: delete_zone <zone>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("zone", out string zone))
                return new WrongArguments("needs a zone label");
            return new Made(new DeleteZone(zone));
        }
    }
}
