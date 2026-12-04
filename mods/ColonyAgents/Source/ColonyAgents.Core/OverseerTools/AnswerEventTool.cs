namespace ColonyAgents.Core
{
    public sealed record AnswerEvent(int Event, string Option) : ColonistAction
    {
        public override string Line => "answer_event " + Event + " " + Option;
        public override bool StartsJob => false;
    }

    public static class AnswerEventTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "answer_event",
            "Answer one event listed under Events waiting for my answer by choosing one of its options, as the player would click it. Postpone leaves the event open for later.",
            new[]
            {
                new ToolParameter("event", "integer", "The event number written after #"),
                new ToolParameter("option", "string", "The option, exactly as listed"),
            },
            Make)
        {
            TextHelp = "answer_event needs an event number and an option: answer_event <number> <option>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("event", out int number) || !arguments.TryText("option", out string option))
                return new WrongArguments("needs an integer event number and an option");
            return new Made(new AnswerEvent(number, option));
        }
    }
}
