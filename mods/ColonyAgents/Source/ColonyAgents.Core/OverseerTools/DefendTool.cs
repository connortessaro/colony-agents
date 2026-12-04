namespace ColonyAgents.Core
{
    public sealed record DefendCell(int CellX, int CellZ) : ColonistAction
    {
        public override string Line => "defend " + CellX + " " + CellZ;
        public override bool StartsJob => false;
    }

    public static class DefendTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "defend",
            "Draft every colonist who can fight and is not down, and send them all to cell x,z to fight there together. Drafted colonists do no work; they stay drafted until stand_down or until no hostile is left on the map.",
            new[] { CellParameters.X, CellParameters.Z },
            Make)
        {
            TextHelp = "defend needs two numbers: defend <x> <z>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return new WrongArguments("needs integer x and z");
            return new Made(new DefendCell(x, z));
        }
    }
}
