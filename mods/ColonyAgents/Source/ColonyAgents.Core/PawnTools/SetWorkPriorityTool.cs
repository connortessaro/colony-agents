using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record SetWorkPriority(string WorkType, int Priority) : ColonistAction
    {
        public override string Line => "set_work_priority " + WorkType + " " + Priority;
    }

    public static class SetWorkPriorityTool
    {
        private static readonly string Help = "set_work_priority needs a work type and a priority from 0 to " + WorkRules.LowestPriority + ": set_work_priority <work type> <priority>";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "set_work_priority",
            "Set your own priority for one work type from My work priorities. RimWorld picks your jobs from these, lowest number first; 0 means you stop doing that work. Your current job goes on.",
            new[]
            {
                new ToolParameter("work", "string", "The work type, as written under My work priorities"),
                new ToolParameter("priority", "integer", "1 first to " + WorkRules.LowestPriority + " last, 0 to stop doing it"),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("work", out string work) || !arguments.TryInt("priority", out int priority) || !WorkRules.IsPriority(priority))
                return new WrongArguments("needs work (a work type) and an integer priority from 0 to " + WorkRules.LowestPriority);
            return new Made(new SetWorkPriority(work, priority));
        }

        private static LineReading ReadLine(string[] words)
        {
            if (words.Length < 2)
                return new LineNotRead(Help);
            return new WordsByName(new Dictionary<string, string> { ["work"] = string.Join(" ", words[..^1]), ["priority"] = words[^1] });
        }
    }
}
