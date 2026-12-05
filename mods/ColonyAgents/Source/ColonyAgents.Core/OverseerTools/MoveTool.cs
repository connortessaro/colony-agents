namespace ColonyAgents.Core
{
    public sealed record MoveColonist(string Colonist, int CellX, int CellZ) : ColonistAction
    {
        public override string Line => "move " + Colonist + " " + CellX + " " + CellZ;
        public override bool StartsJob => false;
    }

    public static class MoveTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "move",
            "Draft one colonist and send them to cell x,z, for example to hold a spot, to pull a badly hurt fighter back, or to guard the shooters. While hostiles are on the map they stand behind cover facing the hostiles when some is within " + CoverRules.SearchRadius + " cells. They stay drafted until stand_down or until no hostile is left on the map.",
            new[] { new ToolParameter("colonist", "string", "The colonist's name"), CellParameters.X, CellParameters.Z },
            Make)
        {
            TextHelp = "move needs a colonist and two numbers: move <colonist> <x> <z>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("colonist", out string colonist) || !arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return new WrongArguments("needs a colonist and integer x and z");
            return new Made(new MoveColonist(colonist, x, z));
        }
    }
}
