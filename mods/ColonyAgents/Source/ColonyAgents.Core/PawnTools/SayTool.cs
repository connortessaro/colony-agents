namespace ColonyAgents.Core
{
    public sealed record Say(string To, string Text) : ColonistAction
    {
        public override string Line => "say " + To + " " + Text;
        public override bool StartsJob => false;
    }

    public static class SayTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "say",
            "Say something to another colonist on your map, within " + (int)SpeechRules.MostCellsAway + " cells. They read it next turn. Your job goes on.",
            new[]
            {
                new ToolParameter("to", "string", "The colonist's name"),
                new ToolParameter("text", "string", "What you say, at most " + SpeechRules.MostCharacters + " characters"),
            },
            Make)
        {
            TextHelp = "say needs a colonist name and words: say <name> <text>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("to", out string hearer) || !arguments.TryText("text", out string spoken))
                return new WrongArguments("needs to (a colonist name) and text");
            return new Made(new Say(hearer, spoken));
        }
    }
}
