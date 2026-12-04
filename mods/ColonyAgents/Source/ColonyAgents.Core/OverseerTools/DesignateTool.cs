using System.Collections.Generic;
using System.Globalization;

namespace ColonyAgents.Core
{
    public enum WorkToMark { Chop, Harvest, Hunt, Mine }

    public sealed record Designate(WorkToMark Work, int CellX, int CellZ, string Label = "") : ColonistAction
    {
        public override string Line => "designate " + MarkRules.Word(Work) + (Label.Length > 0 ? " " + Label : "") + " " + CellX + " " + CellZ;
        public override bool StartsJob => false;
    }

    public static class DesignateTool
    {
        private const string Help = "designate needs work and two numbers: designate <chop|harvest|mine> <x> <z>, or designate hunt <label> <x> <z>";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "designate",
            "Mark at a cell: chop a tree, harvest a ripe plant, hunt a wild animal or mine rock. Colonists with the matching work do it.",
            new[]
            {
                new ToolParameter("work", "string", "chop, harvest, hunt or mine"),
                new ToolParameter("label", "string", "For hunt only: the animal's label, exactly as written in the text", Required: false),
                CellParameters.X,
                CellParameters.Z,
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("work", out string workWord) || !MarkRules.TryReadWork(workWord, out WorkToMark work) || !arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return new WrongArguments("needs work (chop, harvest, hunt or mine) and integer x and z");
            arguments.TryText("label", out string label);
            if (work == WorkToMark.Hunt && label.Length == 0)
                return new WrongArguments("hunt needs label, the animal's label exactly as written in the text");
            return new Made(new Designate(work, x, z, work == WorkToMark.Hunt ? label : ""));
        }

        private static LineReading ReadLine(string[] words)
        {
            if (words.Length < 3 || !MarkRules.TryReadWork(words[0], out WorkToMark work) || !IsNumber(words[^2]) || !IsNumber(words[^1]))
                return new LineNotRead(Help);
            string label = string.Join(" ", words[1..^2]);
            if (work != WorkToMark.Hunt && label.Length > 0)
                return new LineNotRead(Help);
            if (work == WorkToMark.Hunt && label.Length == 0)
                return new LineNotRead("designate hunt needs the animal's label: designate hunt <label> <x> <z>");
            return new WordsByName(new Dictionary<string, string> { ["work"] = words[0], ["label"] = label, ["x"] = words[^2], ["z"] = words[^1] });
        }

        private static bool IsNumber(string word)
        {
            return int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
        }
    }
}
