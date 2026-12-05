using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record TellOverseer(string Text, bool Urgent) : ColonistAction
    {
        public override string Line => "tell_overseer " + (Urgent ? "urgent " : "") + Text;
        public override bool StartsJob => false;
    }

    public static class TellOverseerTool
    {
        private const string Help = "tell_overseer needs words and may start with urgent: tell_overseer [urgent] <text>";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "tell_overseer",
            "Tell the overseer what you need or dislike. It is not on the map, so distance does not matter. It reads it next turn. Your job goes on.",
            new[]
            {
                new ToolParameter("text", "string", "What you tell the overseer, at most " + SpeechRules.MostCharacters + " characters"),
                new ToolParameter("urgent", "boolean", "true only when a life is in danger right now; it calls the overseer at once", Required: false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("text", out string text))
                return new WrongArguments("needs text, what you tell the overseer");
            return new Made(new TellOverseer(text, arguments.IsTrue("urgent")));
        }

        private static LineReading ReadLine(string[] words)
        {
            bool urgent = words.Length > 0 && words[0].ToLowerInvariant() == "urgent";
            string[] textWords = urgent ? words[1..] : words;
            if (textWords.Length == 0)
                return new LineNotRead(Help);
            return new WordsByName(new Dictionary<string, string>
            {
                ["text"] = string.Join(" ", textWords),
                ["urgent"] = urgent ? "true" : "false",
            });
        }
    }
}
