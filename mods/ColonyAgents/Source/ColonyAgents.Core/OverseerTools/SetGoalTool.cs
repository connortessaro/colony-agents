using System;
using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record SetGoal(GoalTerm Term, string Text, string DoneWhen) : ColonistAction
    {
        public override string Line => "set_goal " + (Term == GoalTerm.Long ? "long " : "short ") + Text + " done when " + DoneWhen;
        public override bool StartsJob => false;
    }

    public static class SetGoalTool
    {
        private const string Help = "set_goal needs a term, the goal and how to tell it is done: set_goal <long|short> <goal> done when <how to tell>";
        private const string DoneWhenWords = " done when ";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "set_goal",
            "Set a goal the colony works toward, shown under My goals until I close it with close_goal. A long-term goal is for the season, a short-term goal for the next day or two. I keep at most " + GoalList.MostLong + " long-term and " + GoalList.MostShort + " short-term goals open.",
            new[]
            {
                new ToolParameter("term", "string", "long or short"),
                new ToolParameter("goal", "string", "What the colony should reach"),
                new ToolParameter("done_when", "string", "What I will see in the game when it is done"),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("term", out string term) || !arguments.TryText("goal", out string goal) || !arguments.TryText("done_when", out string doneWhen))
                return new WrongArguments("needs term (long or short), goal and done_when");
            if (term.Equals("long", StringComparison.OrdinalIgnoreCase))
                return new Made(new SetGoal(GoalTerm.Long, goal, doneWhen));
            if (term.Equals("short", StringComparison.OrdinalIgnoreCase))
                return new Made(new SetGoal(GoalTerm.Short, goal, doneWhen));
            return new WrongArguments("needs term long or short, not \"" + term + "\"");
        }

        private static LineReading ReadLine(string[] words)
        {
            if (words.Length < 2)
                return new LineNotRead(Help);
            string rest = string.Join(" ", words[1..]);
            int split = rest.IndexOf(DoneWhenWords, StringComparison.OrdinalIgnoreCase);
            if (split <= 0)
                return new LineNotRead(Help);
            return new WordsByName(new Dictionary<string, string>
            {
                ["term"] = words[0],
                ["goal"] = rest.Substring(0, split),
                ["done_when"] = rest.Substring(split + DoneWhenWords.Length),
            });
        }
    }
}
