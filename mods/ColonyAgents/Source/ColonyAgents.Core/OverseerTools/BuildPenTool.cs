using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record PlacePen(int CornerX, int CornerZ, int InnerWidth, int InnerDepth) : ColonistAction
    {
        public RoomDoor Gate { get; init; } = new RoomDoor(Facing.South);
        public string Material { get; init; } = "";

        public override string Line => "build_pen " + CornerX + " " + CornerZ + " " + InnerWidth + " " + InnerDepth + " " + RoomRules.DoorsText(new[] { Gate })
            + (Material.Length > 0 ? " " + Material : "");
        public override bool StartsJob => false;
    }

    public static class BuildPenTool
    {
        private const string Help = "build_pen needs four numbers: build_pen <x> <z> <width> <depth> [gate side such as east 2] [material]";
        private const string GateHelp = "one side, north, east, south or west, optionally followed by the gate's position along that fence, such as east 2";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "build_pen",
            "Lay out an animal pen in one order: fence blueprints on every cell around the inner area, one fence gate, and a pen marker in the middle. "
                + "x,z is the pen's corner with the lowest x and z; the fence runs from (x,z) to (x+width+1,z+depth+1) and the inner cells from (x+1,z+1) to (x+width,z+depth). "
                + "Walls, doors and fences already there are kept, so a pen can lean on a building. Colonists with Construction work build it; then handlers rope the colony's roaming animals into it, and grazers eat its grass, so a bigger pen feeds more of them. "
                + "Wood: a 10x10 pen needs 43 fences, a gate and a marker, about 100 wood.",
            new[]
            {
                new ToolParameter("x", "integer", "x of the pen's corner fence with the lowest x and z"),
                new ToolParameter("z", "integer", "z of that corner fence"),
                new ToolParameter("width", "integer", "Inner cells along x, " + PenRules.SmallestInnerSide + " to " + PenRules.LargestInnerSide),
                new ToolParameter("depth", "integer", "Inner cells along z, " + PenRules.SmallestInnerSide + " to " + PenRules.LargestInnerSide),
                new ToolParameter("gate", "string", "Where the gate goes: " + GateHelp + ". The position is the inner cell along the fence, counted from 1 at its west or south end; without it the gate sits in the middle. Leave it out for a gate in the middle of the south fence", false),
                new ToolParameter("material", "string", "The stuff to build from, such as wood, steel or granite blocks; leave it out to use one the colony has enough of", false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z) || !arguments.TryInt("width", out int width) || !arguments.TryInt("depth", out int depth))
                return new WrongArguments("needs integer x, z, width and depth");
            var pen = new PlacePen(x, z, width, depth);
            if (arguments.TryText("gate", out string gateText))
            {
                if (!RoomRules.TryReadDoors(gateText, out IReadOnlyList<RoomDoor> gates) || gates.Count != 1)
                    return new WrongArguments("needs gate as " + GateHelp + ", or no gate");
                pen = pen with { Gate = gates[0] };
            }
            arguments.TryText("material", out string material);
            return new Made(pen with { Material = material });
        }

        private static LineReading ReadLine(string[] words)
        {
            if (words.Length < 4 || !words.Take(4).All(word => int.TryParse(word, out _)))
                return new LineNotRead(Help);
            var values = new Dictionary<string, string>
            {
                ["x"] = words[0],
                ["z"] = words[1],
                ["width"] = words[2],
                ["depth"] = words[3],
            };
            int materialStart = 4;
            if (words.Length > 4 && BuildTool.TryReadFacing(words[4], out _))
            {
                materialStart = words.Length > 5 && int.TryParse(words[5], out _) ? 6 : 5;
                values["gate"] = string.Join(" ", words[4..materialStart]);
            }
            if (materialStart < words.Length)
                values["material"] = string.Join(" ", words[materialStart..]);
            return new WordsByName(values);
        }
    }
}
