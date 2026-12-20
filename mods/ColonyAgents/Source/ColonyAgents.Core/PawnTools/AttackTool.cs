namespace ColonyAgents.Core
{
    public sealed record Attack(string Label) : ColonistAction
    {
        public override string Line => "attack " + Label;
        public override bool StartsJob => true;
        public override bool Drafts => true;
    }

    public static class AttackTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "attack",
            "Attack a hostile or wild creature you can see. Shoots if your ranged weapon has ammo, else melee. Drafts you.",
            new[] { new ToolParameter("label", "string", "The creature label, exactly as written in the text") },
            Make)
        {
            TextHelp = "attack needs a creature label: attack <label>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("label", out string label))
                return new WrongArguments("needs a label");
            return new Made(new Attack(label));
        }
    }
}
