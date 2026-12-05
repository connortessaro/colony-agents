namespace ColonyAgents.Core
{
    public sealed record SetPrisonerInteraction(string Prisoner, PrisonerInteraction Interaction) : ColonistAction
    {
        public override string Line => "prisoner_interaction " + PrisonRules.Word(Interaction) + " " + Prisoner;
        public override bool StartsJob => false;
    }

    public static class PrisonerInteractionTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "prisoner_interaction",
            "Set what wardens do with a prisoner, as listed under Prisoners. recruit: talk their resistance down, then recruit them into the colony; reduce_resistance: only talk their resistance down; keep: only feed and tend them; release: let them go home, which pleases their faction. Wardens are colonists with Warden work.",
            new[]
            {
                new ToolParameter("interaction", "string", "recruit, reduce_resistance, keep or release"),
                new ToolParameter("prisoner", "string", "The prisoner's name, exactly as written in the text"),
            },
            Make)
        {
            TextHelp = "prisoner_interaction needs an interaction and a prisoner: prisoner_interaction <recruit|reduce_resistance|keep|release> <prisoner>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("prisoner", out string prisoner) || !arguments.TryText("interaction", out string word))
                return new WrongArguments("needs a prisoner and an interaction: " + PrisonRules.InteractionWords);
            if (!PrisonRules.TryReadInteraction(word, out PrisonerInteraction interaction, out string whyNot))
                return new WrongArguments("cannot do that: " + whyNot);
            return new Made(new SetPrisonerInteraction(prisoner, interaction));
        }
    }
}
