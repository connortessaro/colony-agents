using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record LayFloor(string What, int CellX, int CellZ, int? ToX = null, int? ToZ = null) : ColonistAction
    {
        public override string Line => "lay_floor " + What + " " + CellX + " " + CellZ
            + (ToX is int x2 && ToZ is int z2 ? " " + x2 + " " + z2 : "");
        public override bool StartsJob => false;
    }

    public static class LayFloorTool
    {
        private const string Help = "lay_floor needs a floor and two or four numbers: lay_floor <floor> <x> <z> [<x2> <z2>]";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "lay_floor",
            "Lay a floor, one listed under floors in " + BuildCatalog.Header + ", inside the closed room that holds cell x,z, or over the rectangle from x,z to x2,z2, at most " + FloorRules.MostCells + " cells. "
                + "Cells that already have that floor or cannot take it are left out. Floors make a room cleaner and more beautiful, and colonists like both. "
                + "The result names the cells covered and the cost.",
            new[]
            {
                new ToolParameter("what", "string", "The floor's label, such as wood floor or straw matting"),
                CellParameters.X,
                CellParameters.Z,
                new ToolParameter("x2", "integer", "Corner x of a rectangle; leave x2 and z2 out to floor the room at x,z", false),
                new ToolParameter("z2", "integer", "Corner z of a rectangle", false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("what", out string what) || !arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return new WrongArguments("needs what, the floor's label, and integer x and z");
            bool hasX2 = arguments.TryInt("x2", out int x2);
            bool hasZ2 = arguments.TryInt("z2", out int z2);
            if (!hasX2 && !hasZ2)
                return new Made(new LayFloor(what, x, z));
            if (!hasX2 || !hasZ2)
                return new WrongArguments("needs both integer x2 and z2 for a rectangle, or neither to floor the room at x,z");
            return new Made(new LayFloor(what, x, z, x2, z2));
        }

        private static LineReading ReadLine(string[] words)
        {
            int numbersAt = 0;
            while (numbersAt < words.Length && !int.TryParse(words[numbersAt], out _))
                numbersAt++;
            int numberCount = words.Length - numbersAt;
            if (numbersAt == 0 || (numberCount != 2 && numberCount != 4))
                return new LineNotRead(Help);
            var values = new Dictionary<string, string>
            {
                ["what"] = string.Join(" ", words[..numbersAt]),
                ["x"] = words[numbersAt],
                ["z"] = words[numbersAt + 1],
            };
            if (numberCount == 4)
            {
                values["x2"] = words[numbersAt + 2];
                values["z2"] = words[numbersAt + 3];
            }
            return new WordsByName(values);
        }
    }
}
