namespace ColonyAgents.Core
{
    public sealed record PlaceRoom(int CornerX, int CornerZ, int InnerWidth, int InnerDepth) : ColonistAction
    {
        public override string Line => "build_room " + CornerX + " " + CornerZ + " " + InnerWidth + " " + InnerDepth;
        public override bool StartsJob => false;
    }

    public static class BuildRoomTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "build_room",
            "Lay out one closed room in one order: wall blueprints on every cell around the inner area and one door, in a material the colony has. "
                + "x,z is the room's corner with the lowest x and z; the walls run from (x,z) to (x+width+1,z+depth+1) and the inner cells from (x+1,z+1) to (x+width,z+depth). "
                + "Walls and doors already there are kept. Colonists with Construction work build it; once it is closed, the game marks its roof and they build that too. "
                + "Wood: a 3x3 room needs 15 walls and a door, 100 wood.",
            new[]
            {
                new ToolParameter("x", "integer", "x of the room's corner wall with the lowest x and z"),
                new ToolParameter("z", "integer", "z of that corner wall"),
                new ToolParameter("width", "integer", "Inner cells along x, " + RoomRules.SmallestInnerSide + " to " + RoomRules.LargestInnerSide),
                new ToolParameter("depth", "integer", "Inner cells along z, " + RoomRules.SmallestInnerSide + " to " + RoomRules.LargestInnerSide),
            },
            Make)
        {
            TextHelp = "build_room needs four numbers: build_room <x> <z> <width> <depth>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z) || !arguments.TryInt("width", out int width) || !arguments.TryInt("depth", out int depth))
                return new WrongArguments("needs integer x, z, width and depth");
            return new Made(new PlaceRoom(x, z, width, depth));
        }
    }
}
