namespace ColonyAgents.Core
{
    public sealed record Rescue(string Patient) : ColonistAction
    {
        public override string Line => "rescue " + Patient;
        public override bool StartsJob => true;
    }

    public static class RescueTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "rescue",
            "Carry a downed colonist to a free bed, a medical bed first, where they can rest and be tended. Only a downed colonist can be carried. A hostile near them can hit you on the way, so deal with it first.",
            new[] { new ToolParameter("patient", "string", "The downed colonist's name, as written under Other colonists") },
            Make)
        {
            TextHelp = "rescue needs a colonist: rescue <patient>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("patient", out string patient))
                return new WrongArguments("needs patient, the downed colonist's name");
            return new Made(new Rescue(patient));
        }
    }
}
