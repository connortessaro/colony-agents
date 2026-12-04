using System;
using System.Collections.Generic;
using System.Globalization;

namespace ColonyAgents.Core
{
    public enum Facing { North, East, South, West }

    public sealed record PlaceBuilding(string What, int CellX, int CellZ, Facing? Rotation = null, string Material = "") : ColonistAction
    {
        public override string Line => "build " + What + " " + CellX + " " + CellZ
            + (Rotation is Facing facing ? " " + BuildTool.Word(facing) : "")
            + (Material.Length > 0 ? " " + Material : "");
        public override bool StartsJob => false;
    }

    public static class BuildTool
    {
        private const string Help = "build needs a building and two numbers: build <building> <x> <z> [north|east|south|west] [material]";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "build",
            "Place one building, any listed under Buildings I can build, with its center at a cell; colonists with Construction work build it. A building bigger than one cell also covers cells next to x,z, and the result names them. Costs are listed with the buildings; a bare number there is stuff, which is wood, steel, stone blocks or another material, and without material build uses one the colony has enough of.",
            new[]
            {
                new ToolParameter("what", "string", "The building's label, as listed under Buildings I can build"),
                CellParameters.X,
                CellParameters.Z,
                new ToolParameter("rotation", "string", "north, east, south or west; leave it out for the game's default", false),
                new ToolParameter("material", "string", "The stuff to build it from, such as wood, steel or granite blocks; leave it out to use one the colony has enough of", false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        public static string Word(Facing facing)
        {
            return facing.ToString().ToLowerInvariant();
        }

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("what", out string what) || !arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return new WrongArguments("needs what, the building's label, and integer x and z");
            Facing? rotation = null;
            if (arguments.TryText("rotation", out string rotationWord))
            {
                if (!TryReadFacing(rotationWord, out Facing facing))
                    return new WrongArguments("needs rotation as north, east, south or west, or no rotation");
                rotation = facing;
            }
            arguments.TryText("material", out string material);
            return new Made(new PlaceBuilding(what, x, z, rotation, material));
        }

        private static LineReading ReadLine(string[] words)
        {
            int cellAt = FirstTwoNumbers(words);
            if (cellAt <= 0)
                return new LineNotRead(Help);
            var values = new Dictionary<string, string>
            {
                ["what"] = string.Join(" ", words[..cellAt]),
                ["x"] = words[cellAt],
                ["z"] = words[cellAt + 1],
            };
            string[] rest = words[(cellAt + 2)..];
            if (rest.Length > 0 && TryReadFacing(rest[0], out _))
            {
                values["rotation"] = rest[0];
                rest = rest[1..];
            }
            if (rest.Length > 0)
                values["material"] = string.Join(" ", rest);
            return new WordsByName(values);
        }

        private static int FirstTwoNumbers(string[] words)
        {
            for (int index = 0; index + 1 < words.Length; index++)
            {
                if (IsWholeNumber(words[index]) && IsWholeNumber(words[index + 1]))
                    return index;
            }
            return -1;
        }

        private static bool IsWholeNumber(string word)
        {
            return int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
        }

        private static bool TryReadFacing(string word, out Facing facing)
        {
            foreach (Facing each in Enum.GetValues(typeof(Facing)))
            {
                if (string.Equals(word.Trim(), Word(each), StringComparison.OrdinalIgnoreCase))
                {
                    facing = each;
                    return true;
                }
            }
            facing = Facing.North;
            return false;
        }
    }
}
