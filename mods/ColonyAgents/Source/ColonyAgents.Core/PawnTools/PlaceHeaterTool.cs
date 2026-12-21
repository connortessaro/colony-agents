namespace ColonyAgents.Core
{
    public sealed record PlaceHeater(int CellX, int CellZ) : ColonyProject
    {
        public override string Line => "place_heater " + CellX + " " + CellZ;
    }

    public static class PlaceHeaterTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "place_heater",
            "Place a blueprint for a heat source at cell x,z inside a room with walls and a roof: an electric heater when the colony has researched electricity, a powered conduit runs within " + HeatRules.PowerReachCells + " cells, a builder has the Construction skill for it and the map has its materials, otherwise a campfire, which burns wood. Colonists with Construction work build it. A cell outdoors or in a room open to the sky is refused, because the heat escapes. Your current job goes on.",
            new[]
            {
                new ToolParameter("x", "integer", "Cell x inside the room to heat"),
                new ToolParameter("z", "integer", "Cell z inside the room to heat"),
            },
            Make)
        {
            TextHelp = "place_heater needs a cell inside the room to heat: place_heater <x> <z>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return new WrongArguments("needs integer x and z, a cell inside the room to heat");
            return new Made(new PlaceHeater(x, z));
        }
    }
}
