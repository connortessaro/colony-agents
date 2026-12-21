namespace ColonyAgents.Core
{
    public sealed record FightFire(int CellX, int CellZ) : ColonistAction
    {
        public override string Line => "fight_fire " + CellX + " " + CellZ;
        public override bool StartsJob => true;
    }

    public static class FightFireTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "fight_fire",
            "Beat out the fire at cell x,z, as listed under In sight, then the other fires near it, nearest first, until none are left. A fire left alone spreads and burns buildings, crops and stock.",
            new[]
            {
                new ToolParameter("x", "integer", "Cell x of a burning cell"),
                new ToolParameter("z", "integer", "Cell z of a burning cell"),
            },
            Make)
        {
            TextHelp = "fight_fire needs a burning cell: fight_fire <x> <z>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return new WrongArguments("needs integer x and z, a burning cell");
            return new Made(new FightFire(x, z));
        }
    }
}
