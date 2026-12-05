namespace ColonyAgents.Core
{
    public sealed record TellColonists(string To, string Text) : ColonistAction
    {
        public override string Line => "tell " + To + " " + Text;
        public override bool StartsJob => false;
    }

    public static class TellTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "tell",
            "Tell one colonist or everyone why I gave an order, my plan, or what I would like them to do. They read it next turn, marked as from the overseer, and decide what to do with it.",
            new[]
            {
                new ToolParameter("to", "string", "A colonist's name, or everyone"),
                new ToolParameter("text", "string", "What I tell them, at most " + SpeechRules.MostCharacters + " characters"),
            },
            Make)
        {
            TextHelp = "tell needs a colonist name or everyone, and words: tell <name|everyone> <text>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("to", out string to) || !arguments.TryText("text", out string text))
                return new WrongArguments("needs to (a colonist name or everyone) and text");
            return new Made(new TellColonists(to, text));
        }
    }
}
