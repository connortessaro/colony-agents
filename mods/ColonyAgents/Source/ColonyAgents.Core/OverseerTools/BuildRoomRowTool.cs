using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record PlaceRoomRow(int CornerX, int CornerZ, int Count, int InnerWidth, int InnerDepth, Facing DoorSide, string Material = "") : ColonistAction
    {
        public override string Line => "build_room_row " + CornerX + " " + CornerZ + " " + Count + " " + InnerWidth + " " + InnerDepth + " " + BuildTool.Word(DoorSide)
            + (Material.Length > 0 ? " " + Material : "");
        public override bool StartsJob => false;
    }

    public static class BuildRoomRowTool
    {
        private const string Help = "build_room_row needs five numbers and a door side: build_room_row <x> <z> <count> <width> <depth> <north|east|south|west> [material]";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "build_room_row",
            "Lay out a row of equal closed rooms that share their walls, such as bedrooms, in one order, each with one door in the middle of the wall on the doors side. "
                + "x,z is the corner with the lowest x and z of the whole row. With doors north or south the rooms run east along x and the row covers (x,z) to (x+count*(width+1),z+depth+1); "
                + "with doors east or west they run north along z and it covers (x,z) to (x+width+1,z+count*(depth+1)). "
                + "Walls and doors already there are kept. The result names each room's inner cells and door.",
            new[]
            {
                new ToolParameter("x", "integer", "x of the row's corner wall with the lowest x and z"),
                new ToolParameter("z", "integer", "z of that corner wall"),
                new ToolParameter("count", "integer", "How many rooms, 1 to " + RoomRules.MostRoomsInARow),
                new ToolParameter("width", "integer", "Inner cells of each room along x, " + RoomRules.SmallestInnerSide + " to " + RoomRules.LargestInnerSide),
                new ToolParameter("depth", "integer", "Inner cells of each room along z, " + RoomRules.SmallestInnerSide + " to " + RoomRules.LargestInnerSide),
                new ToolParameter("doors", "string", "The side every door faces: north, east, south or west"),
                new ToolParameter("material", "string", "The stuff to build walls and doors from, such as wood, steel or granite blocks; leave it out to use one the colony has enough of", false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z) || !arguments.TryInt("count", out int count)
                || !arguments.TryInt("width", out int width) || !arguments.TryInt("depth", out int depth))
                return new WrongArguments("needs integer x, z, count, width and depth");
            if (!arguments.TryText("doors", out string side) || !BuildTool.TryReadFacing(side, out Facing doorSide))
                return new WrongArguments("needs doors as north, east, south or west");
            arguments.TryText("material", out string material);
            return new Made(new PlaceRoomRow(x, z, count, width, depth, doorSide, material));
        }

        private static LineReading ReadLine(string[] words)
        {
            if (words.Length < 6 || !words.Take(5).All(word => int.TryParse(word, out _)))
                return new LineNotRead(Help);
            var values = new Dictionary<string, string>
            {
                ["x"] = words[0],
                ["z"] = words[1],
                ["count"] = words[2],
                ["width"] = words[3],
                ["depth"] = words[4],
                ["doors"] = words[5],
            };
            if (words.Length > 6)
                values["material"] = string.Join(" ", words[6..]);
            return new WordsByName(values);
        }
    }
}
