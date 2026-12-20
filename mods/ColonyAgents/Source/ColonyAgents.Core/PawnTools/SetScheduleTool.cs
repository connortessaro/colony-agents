namespace ColonyAgents.Core
{
    public sealed record SetSchedule(int FromHour, int ToHour, ScheduleKind Kind) : ColonistAction
    {
        public override string Line => "set_schedule " + FromHour + " " + ToHour + " " + ScheduleRules.Word(Kind);
    }

    public static class SetScheduleTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "set_schedule",
            "Set what you do in a range of hours of your day: sleep, work (no recreation), recreation, or anything. Hours run 0 to " + ScheduleRules.LastHour + " and wrap past midnight, so from 22 to 5 covers the night. You keep at least " + ScheduleRules.FewestSleepHours + " sleep hours a day. Your current job goes on.",
            new[]
            {
                new ToolParameter("from_hour", "integer", "First hour, 0 to " + ScheduleRules.LastHour),
                new ToolParameter("to_hour", "integer", "Last hour, 0 to " + ScheduleRules.LastHour + ", included"),
                new ToolParameter("kind", "string", ScheduleRules.KindsToSet),
            },
            Make)
        {
            TextHelp = "set_schedule needs two hours from 0 to " + ScheduleRules.LastHour + " and a kind: set_schedule <from> <to> <sleep|work|recreation|anything>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("from_hour", out int fromHour) || !ScheduleRules.IsHour(fromHour)
                || !arguments.TryInt("to_hour", out int toHour) || !ScheduleRules.IsHour(toHour)
                || !arguments.TryText("kind", out string word) || !ScheduleRules.TryReadKindToSet(word, out ScheduleKind kind))
                return new WrongArguments("needs from_hour and to_hour from 0 to " + ScheduleRules.LastHour + ", and kind as " + ScheduleRules.KindsToSet);
            return new Made(new SetSchedule(fromHour, toHour, kind));
        }
    }
}
