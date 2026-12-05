using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum WorkToMark { Chop, Harvest, Mine }

    public sealed record Designate(WorkToMark Work, int CellX, int CellZ) : ColonistAction
    {
        public override string Line => "designate " + MarkRules.Word(Work) + " " + CellX + " " + CellZ;
        public override bool StartsJob => false;
    }

    public sealed record MapCell(int X, int Z);

    public sealed record HuntAnimals(string Label, int Count = 1, MapCell? Near = null) : ColonistAction
    {
        public override string Line => "designate hunt " + Label + (Count > 1 ? " " + Count : "") + (Near == null ? "" : " " + Near.X + " " + Near.Z);
        public override bool StartsJob => false;
    }

    public static class DesignateTool
    {
        private const string HuntWord = "hunt";

        private const string Help = "designate needs work and a cell: designate <chop|harvest|mine> <x> <z>, or designate hunt <label> [count] [x z]";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "designate",
            "Mark at a cell: chop a tree, harvest a ripe plant or mine rock. Or mark wild animals to hunt by kind: the nearest ones to the colony, or the nearest to a cell when x and z are given. Colonists with the matching work do it; hunters need a ranged weapon.",
            new[]
            {
                new ToolParameter("work", "string", "chop, harvest, hunt or mine"),
                new ToolParameter("label", "string", "For hunt only: the animal's kind, such as hare", Required: false),
                new ToolParameter("count", "integer", "For hunt only: how many of the kind to hunt, 1 to " + MarkRules.MostAnimalsToHunt + "; leave it out for one", Required: false),
                new ToolParameter("x", "integer", "Cell x; for hunt, leave it out to hunt near the colony", Required: false),
                new ToolParameter("z", "integer", "Cell z; for hunt, leave it out to hunt near the colony", Required: false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (arguments.TryText("work", out string workWord) && IsHunt(workWord))
                return MakeHunt(arguments);
            if (!MarkRules.TryReadWork(workWord, out WorkToMark work) || !arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return new WrongArguments("needs work (chop, harvest, hunt or mine) and integer x and z");
            return new Made(new Designate(work, x, z));
        }

        private static MakeResult MakeHunt(ToolArguments arguments)
        {
            if (!arguments.TryText("label", out string label))
                return new WrongArguments("hunt needs label, the animal's kind, such as hare");
            int count = arguments.TryInt("count", out int asked) ? asked : 1;
            if (count < 1 || count > MarkRules.MostAnimalsToHunt)
                return new WrongArguments("hunt needs count from 1 to " + MarkRules.MostAnimalsToHunt);
            MapCell? near = arguments.TryInt("x", out int x) && arguments.TryInt("z", out int z) ? new MapCell(x, z) : null;
            return new Made(new HuntAnimals(label, count, near));
        }

        private static LineReading ReadLine(string[] words)
        {
            if (words.Length > 0 && IsHunt(words[0]))
                return ReadHuntLine(words[1..]);
            if (words.Length != 3 || !MarkRules.TryReadWork(words[0], out _) || !IsNumber(words[1]) || !IsNumber(words[2]))
                return new LineNotRead(Help);
            return new WordsByName(new Dictionary<string, string> { ["work"] = words[0], ["x"] = words[1], ["z"] = words[2] });
        }

        private static LineReading ReadHuntLine(string[] words)
        {
            int numbersAtEnd = Enumerable.Reverse(words).TakeWhile(IsNumber).Count();
            string[] label = words[..^numbersAtEnd];
            string[] numbers = words[^numbersAtEnd..];
            if (label.Length == 0 || numbers.Length > 3)
                return new LineNotRead("designate hunt needs the animal's kind: designate hunt <label> [count] [x z]");
            var values = new Dictionary<string, string> { ["work"] = HuntWord, ["label"] = string.Join(" ", label) };
            if (numbers.Length % 2 == 1)
                values["count"] = numbers[0];
            if (numbers.Length >= 2)
            {
                values["x"] = numbers[^2];
                values["z"] = numbers[^1];
            }
            return new WordsByName(values);
        }

        private static bool IsHunt(string word)
        {
            return word.Trim().ToLowerInvariant() == HuntWord;
        }

        private static bool IsNumber(string word)
        {
            return int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
        }
    }
}
