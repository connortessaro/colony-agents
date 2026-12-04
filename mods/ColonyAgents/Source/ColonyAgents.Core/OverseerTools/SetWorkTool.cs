using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record SetColonistWork(string Colonist, string WorkType, int Priority) : ColonistAction
    {
        public override string Line => "set_work " + Colonist + " " + WorkType + " " + Priority;
        public override bool StartsJob => false;
    }

    public static class SetWorkTool
    {
        private static readonly string Help = "set_work needs a colonist, a work type and a priority from 0 to " + WorkRules.LowestPriority + ": set_work <colonist> <type> <priority>";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "set_work",
            "Set one colonist's priority for a work type. Colonists do the work with the lowest number first; 0 means they never do it.",
            new[]
            {
                new ToolParameter("colonist", "string", "The colonist's name"),
                new ToolParameter("type", "string", "The work type"),
                new ToolParameter("priority", "integer", "1 first to 4 last, 0 off"),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("colonist", out string colonist) || !arguments.TryText("type", out string type) || !arguments.TryInt("priority", out int priority) || !WorkRules.IsPriority(priority))
                return new WrongArguments("needs a colonist, a type and an integer priority from 0 to " + WorkRules.LowestPriority);
            return new Made(new SetColonistWork(colonist, type, priority));
        }

        private static LineReading ReadLine(string[] words)
        {
            if (words.Length < 3)
                return new LineNotRead(Help);
            return new WordsByName(new Dictionary<string, string> { ["colonist"] = words[0], ["type"] = string.Join(" ", words[1..^1]), ["priority"] = words[^1] });
        }
    }
}
