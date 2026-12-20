using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record PlaceRoom(int CornerX, int CornerZ, int InnerWidth, int InnerDepth) : ColonistAction
    {
        public IReadOnlyList<RoomDoor> Doors { get; init; } = Array.Empty<RoomDoor>();
        public string Material { get; init; } = "";

        public override string Line => "build_room " + CornerX + " " + CornerZ + " " + InnerWidth + " " + InnerDepth
            + (Doors.Count > 0 ? " " + RoomRules.DoorsText(Doors) : "")
            + (Material.Length > 0 ? " " + Material : "");
    }

    public static class BuildRoomTool
    {
        private const string Help = "build_room needs four numbers: build_room <x> <z> <width> <depth> [doors such as east 2 north] [material]";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "build_room",
            "Lay out one closed room in one order: wall blueprints on every cell around the inner area and its doors. "
                + "x,z is the room's corner with the lowest x and z; the walls run from (x,z) to (x+width+1,z+depth+1) and the inner cells from (x+1,z+1) to (x+width,z+depth). "
                + "Walls and doors already there are kept, so a room placed against another room shares its wall: to put a room east of one whose east wall is at x=14, start the new room at x=14. "
                + "Colonists with Construction work build it; once it is closed, the game marks its roof and they build that too. "
                + "A wall that would close off a door is refused. Wood: a 3x3 room needs 15 walls and a door, 100 wood. Your current job goes on.",
            new[]
            {
                new ToolParameter("x", "integer", "x of the room's corner wall with the lowest x and z"),
                new ToolParameter("z", "integer", "z of that corner wall"),
                new ToolParameter("width", "integer", "Inner cells along x, " + RoomRules.SmallestInnerSide + " to " + RoomRules.LargestInnerSide),
                new ToolParameter("depth", "integer", "Inner cells along z, " + RoomRules.SmallestInnerSide + " to " + RoomRules.LargestInnerSide),
                new ToolParameter("doors", "string", "Where the doors go: " + RoomRules.DoorsHelp + ". The position is the inner cell along the wall, counted from 1 at its west or south end; without it the door sits in the middle. Leave it out for one door in the middle of the south wall", false),
                new ToolParameter("material", "string", "The stuff to build walls and doors from, such as wood, steel or granite blocks; leave it out to use one the colony has enough of", false),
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
            IReadOnlyList<RoomDoor> doors = Array.Empty<RoomDoor>();
            if (arguments.TryText("doors", out string doorsText) && !RoomRules.TryReadDoors(doorsText, out doors))
                return new WrongArguments("needs doors as " + RoomRules.DoorsHelp + ", or no doors");
            arguments.TryText("material", out string material);
            return new Made(new PlaceRoom(x, z, width, depth) { Doors = doors, Material = material });
        }

        private static LineReading ReadLine(string[] words)
        {
            if (words.Length < 4 || !words.Take(4).All(NumberWords.IsWholeNumber))
                return new LineNotRead(Help);
            var values = new Dictionary<string, string>
            {
                ["x"] = words[0],
                ["z"] = words[1],
                ["width"] = words[2],
                ["depth"] = words[3],
            };
            int doorWordsEnd = 4;
            while (doorWordsEnd < words.Length && IsDoorWord(words[doorWordsEnd], words[doorWordsEnd - 1], doorWordsEnd > 4))
                doorWordsEnd++;
            if (doorWordsEnd > 4)
                values["doors"] = string.Join(" ", words[4..doorWordsEnd]);
            if (doorWordsEnd < words.Length)
                values["material"] = string.Join(" ", words[doorWordsEnd..]);
            return new WordsByName(values);
        }

        private static bool IsDoorWord(string word, string wordBefore, bool afterADoorWord)
        {
            string trimmed = word.TrimEnd(',');
            if (BuildTool.TryReadFacing(trimmed, out _))
                return true;
            return afterADoorWord && NumberWords.IsWholeNumber(trimmed) && BuildTool.TryReadFacing(wordBefore.TrimEnd(','), out _);
        }
    }
}
