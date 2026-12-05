using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record TameAnimal(PawnTarget Target) : ColonistAction
    {
        public override string Line => "tame " + Target.Words;
        public override bool StartsJob => false;
    }

    public static class TameTool
    {
        private const string Help = "tame needs an animal kind or a cell: tame <kind>, or tame <x> <z>";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "tame",
            "Mark a wild animal, as listed under Wild animals I can tame, for taming. Give its kind to mark the nearest one of that kind not yet marked, or a cell to mark the animal nearest that cell. A colonist with Handling work and enough Animals skill tames it over several tries with food. A tamed animal joins the colony and eats every day.",
            new[]
            {
                new ToolParameter("label", "string", "The animal's kind, such as muffalo", Required: false),
                new ToolParameter("x", "integer", "The animal's cell x, instead of label", Required: false),
                new ToolParameter("z", "integer", "The animal's cell z, instead of label", Required: false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (arguments.TryInt("x", out int x) && arguments.TryInt("z", out int z))
                return new Made(new TameAnimal(new PawnAtCell(x, z)));
            if (arguments.TryText("label", out string label))
                return new Made(new TameAnimal(new PawnNamed(label)));
            return new WrongArguments("needs label, or integer x and z, of a wild animal");
        }

        private static LineReading ReadLine(string[] words)
        {
            if (words.Length == 2 && int.TryParse(words[0], out _) && int.TryParse(words[1], out _))
                return new WordsByName(new Dictionary<string, string> { ["x"] = words[0], ["z"] = words[1] });
            if (words.Length == 0)
                return new LineNotRead(Help);
            return new WordsByName(new Dictionary<string, string> { ["label"] = string.Join(" ", words) });
        }
    }
}
