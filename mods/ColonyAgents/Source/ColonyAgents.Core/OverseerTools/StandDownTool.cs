using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record StandDown(string Colonist = "") : ColonistAction
    {
        public override string Line => "stand_down" + (Colonist.Length > 0 ? " " + Colonist : "");
        public override bool StartsJob => false;
    }

    public static class StandDownTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "stand_down",
            "Undraft one colonist, or with no colonist named every colonist drafted by defend or move; they go back to their work.",
            new[] { new ToolParameter("colonist", "string", "The colonist's name; leave out to undraft everyone I drafted", Required: false) },
            Make)
        {
            TextHelp = "stand_down may name one colonist: stand_down [colonist]",
            ReadLine = words => words.Length > 1
                ? new LineNotRead("stand_down may name one colonist: stand_down [colonist]")
                : new WordsByName(new Dictionary<string, string> { ["colonist"] = words.Length == 1 ? words[0] : "" }),
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            arguments.TryText("colonist", out string colonist);
            return new Made(new StandDown(colonist));
        }
    }
}
