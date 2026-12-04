namespace ColonyAgents.Core
{
    public sealed record ConnectPower(int CellX, int CellZ) : ColonistAction
    {
        public override string Line => "connect_power " + CellX + " " + CellZ;
        public override bool StartsJob => false;
    }

    public static class ConnectPowerTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "connect_power",
            "Bring power to the building at cell x,z, or to the cell where one will stand: lay power conduit blueprints from the nearest net with a generator, or from a planned generator, in the cheapest conduit the colony can build. "
                + "A building connects to conduit within " + ConduitRoutes.ReachCells + " cells of it, so the conduit stops that close. Cells that already carry power get no new conduit. "
                + "The result names how many conduits it placed and the cells at both ends.",
            new[]
            {
                CellParameters.X,
                CellParameters.Z,
            },
            Make)
        {
            TextHelp = "connect_power needs a cell: connect_power <x> <z>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return new WrongArguments("needs integer x and z");
            return new Made(new ConnectPower(x, z));
        }
    }
}
