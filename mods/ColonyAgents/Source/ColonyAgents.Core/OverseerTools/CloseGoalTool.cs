using System;

namespace ColonyAgents.Core
{
    public sealed record CloseGoal(int Number, GoalEnding Ending, string Note) : ColonistAction
    {
        public override string Line => "close_goal " + Number + (Ending == GoalEnding.Done ? " done " : " dropped ") + Note;
        public override bool StartsJob => false;
    }

    public static class CloseGoalTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "close_goal",
            "Close one of my goals by its number under My goals: done when the game shows it is reached, dropped when it no longer makes sense.",
            new[]
            {
                new ToolParameter("number", "integer", "The goal's number"),
                new ToolParameter("outcome", "string", "done or dropped"),
                new ToolParameter("note", "string", "What happened, in a few words"),
            },
            Make)
        {
            TextHelp = "close_goal needs a number, done or dropped, and a note: close_goal <number> <done|dropped> <note>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("number", out int number) || !arguments.TryText("outcome", out string outcome) || !arguments.TryText("note", out string note))
                return new WrongArguments("needs number, outcome (done or dropped) and note");
            if (outcome.Equals("done", StringComparison.OrdinalIgnoreCase))
                return new Made(new CloseGoal(number, GoalEnding.Done, note));
            if (outcome.Equals("dropped", StringComparison.OrdinalIgnoreCase))
                return new Made(new CloseGoal(number, GoalEnding.Dropped, note));
            return new WrongArguments("needs outcome done or dropped, not \"" + outcome + "\"");
        }
    }
}
