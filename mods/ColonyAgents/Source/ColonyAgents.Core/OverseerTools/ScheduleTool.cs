namespace ColonyAgents.Core
{
    public sealed record SetSchedule(string Colonist, int FromHour, int ToHour, ScheduleKind Kind) : ColonistAction
    {
        public override string Line => "schedule " + Colonist + " " + FromHour + " " + ToHour + " " + ScheduleRules.Word(Kind);
        public override bool StartsJob => false;
    }

    public static class ScheduleTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "schedule",
            "Set what a colonist, or all colonists, may do in a range of hours of the day: sleep, work (no recreation), joy (recreation only) or anything. Hours run 0 to 23 and wrap past midnight, so from 22 to 5 covers the night. Every colonist keeps at least " + ScheduleRules.FewestSleepHours + " sleep hours a day.",
            new[]
            {
                new ToolParameter("colonist", "string", "The colonist's name, or all"),
                new ToolParameter("from_hour", "integer", "First hour, 0 to 23"),
                new ToolParameter("to_hour", "integer", "Last hour, 0 to 23, included"),
                new ToolParameter("kind", "string", ScheduleRules.KindsToSet),
            },
            Make)
        {
            TextHelp = "schedule needs a colonist or all, two hours from 0 to " + ScheduleRules.LastHour + " and a kind: schedule <colonist> <from> <to> <sleep|work|joy|anything>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("colonist", out string colonist)
                || !arguments.TryInt("from_hour", out int fromHour) || !ScheduleRules.IsHour(fromHour)
                || !arguments.TryInt("to_hour", out int toHour) || !ScheduleRules.IsHour(toHour)
                || !arguments.TryText("kind", out string word) || !ScheduleRules.TryReadKindToSet(word, out ScheduleKind kind))
                return new WrongArguments("needs a colonist or all, from_hour and to_hour from 0 to " + ScheduleRules.LastHour + ", and kind as " + ScheduleRules.KindsToSet);
            return new Made(new SetSchedule(colonist, fromHour, toHour, kind));
        }
    }
}
