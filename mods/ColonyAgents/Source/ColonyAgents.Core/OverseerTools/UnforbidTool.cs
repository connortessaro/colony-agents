namespace ColonyAgents.Core
{
    public sealed record Unforbid(string What) : ColonistAction
    {
        public override string Line => "unforbid " + What;
        public override bool StartsJob => false;
    }

    public static class UnforbidTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "unforbid",
            "Unforbid items on the home map that colonists can see, so they haul and use them. Colonists never touch forbidden items.",
            new[]
            {
                new ToolParameter("what", "string", "everything, a category such as meals, or an item label such as simple meal"),
            },
            Make)
        {
            TextHelp = "unforbid needs what: unforbid <everything|category|item>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("what", out string what))
                return new WrongArguments("needs what: everything, a category or an item label");
            return new Made(new Unforbid(what));
        }
    }
}
