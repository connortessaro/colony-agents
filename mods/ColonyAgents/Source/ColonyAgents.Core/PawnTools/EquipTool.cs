namespace ColonyAgents.Core
{
    public sealed record Equip(string Label) : ColonistAction
    {
        public override string Line => "equip " + Label;
        public override bool StartsJob => true;
    }

    public static class EquipTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "equip",
            "Walk to a weapon on the map you have seen, take it in your hands and drop the weapon you hold. Attack shoots a ranged weapon only with ammo for it in your inventory.",
            new[] { new ToolParameter("label", "string", "The weapon label, exactly as written in the text") },
            Make)
        {
            TextHelp = "equip needs an item label: equip <label>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("label", out string label))
                return new WrongArguments("needs a label");
            return new Made(new Equip(label));
        }
    }
}
