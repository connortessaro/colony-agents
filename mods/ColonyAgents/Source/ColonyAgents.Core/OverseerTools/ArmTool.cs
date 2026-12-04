namespace ColonyAgents.Core
{
    public sealed record ArmColonist(string Colonist, string Weapon) : ColonistAction
    {
        public override string Line => "arm " + Colonist + " " + Weapon;
        public override bool StartsJob => false;
    }

    public static class ArmTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "arm",
            "Send one colonist to a weapon lying on the home map, as listed under Weapons lying on the home map, to equip it; the weapon they hold is dropped. A gun shoots only with ammo for it carried, so the colonist also picks up ammo for a gun when it lies on the map.",
            new[] { new ToolParameter("colonist", "string", "The colonist's name"), new ToolParameter("weapon", "string", "The weapon label, exactly as written in the text") },
            Make)
        {
            TextHelp = "arm needs a colonist and a weapon label: arm <colonist> <weapon>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("colonist", out string colonist) || !arguments.TryText("weapon", out string weapon))
                return new WrongArguments("needs a colonist and a weapon label");
            return new Made(new ArmColonist(colonist, weapon));
        }
    }
}
