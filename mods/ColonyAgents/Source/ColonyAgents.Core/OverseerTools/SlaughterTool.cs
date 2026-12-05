using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record SlaughterAnimals(string Label, int Count) : ColonistAction
    {
        public override string Line => "slaughter " + Label + " " + Count;
        public override bool StartsJob => false;
    }

    public static class SlaughterTool
    {
        private const string Help = "slaughter needs a colony animal's name or kind: slaughter <name or kind> [count]";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "slaughter",
            "Mark colony animals, as listed under Colony animals, to slaughter for meat and leather. Give a name to slaughter that animal, or a kind and a count to slaughter that many of the kind; then untrained animals go first and animals bonded to a colonist are skipped. A colonist with Handling work does it.",
            new[]
            {
                new ToolParameter("label", "string", "The animal's name, or its kind such as muffalo"),
                new ToolParameter("count", "integer", "How many of the kind to slaughter; leave it out for one", Required: false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("label", out string label))
                return new WrongArguments("needs label, a colony animal's name or kind");
            int count = arguments.TryInt("count", out int asked) ? asked : 1;
            if (count < 1)
                return new WrongArguments("needs count of at least 1");
            return new Made(new SlaughterAnimals(label, count));
        }

        private static LineReading ReadLine(string[] words)
        {
            if (words.Length == 0)
                return new LineNotRead(Help);
            var values = new Dictionary<string, string>();
            if (words.Length > 1 && int.TryParse(words[^1], out _))
            {
                values["count"] = words[^1];
                words = words[..^1];
            }
            values["label"] = string.Join(" ", words);
            return new WordsByName(values);
        }
    }
}
