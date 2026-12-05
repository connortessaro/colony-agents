using System;
using System.Collections.Generic;
using System.Globalization;

namespace ColonyAgents.Core
{
    public abstract record PawnTarget
    {
        public abstract string Words { get; }
    }

    public sealed record PawnNamed(string Label) : PawnTarget
    {
        public override string Words => Label;
    }

    public sealed record PawnAtCell(int X, int Z) : PawnTarget
    {
        public override string Words => X + " " + Z;
    }

    public sealed record CapturePawn(PawnTarget Target, string Colonist = "", string AngerFaction = "") : ColonistAction
    {
        public override string Line => "capture " + Target.Words + (Colonist.Length > 0 ? " by " + Colonist : "") + (AngerFaction.Length > 0 ? " angering " + AngerFaction : "");
        public override bool StartsJob => false;
    }

    public static class CaptureTool
    {
        private const string Help = "capture needs a downed pawn's label or cell: capture <label>, or capture <x> <z>, then optionally by <colonist> and angering <faction>";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "capture",
            "Send a colonist to carry a downed pawn, as listed under Downed hostiles that can be captured, to a free prisoner bed, where they become a prisoner. Give the label or the cell. The nearest colonist who can reach the pawn goes, unless I name one. Needs a free prisoner bed, made with prison_bed. Capturing a pawn of a faction that is not hostile angers that faction, so it is refused unless I set anger_faction to that faction's name.",
            new[]
            {
                new ToolParameter("label", "string", "The pawn's name or label, exactly as written in the text", Required: false),
                new ToolParameter("x", "integer", "The pawn's cell x, instead of label", Required: false),
                new ToolParameter("z", "integer", "The pawn's cell z, instead of label", Required: false),
                new ToolParameter("colonist", "string", "The colonist who captures; leave out to send the nearest one", Required: false),
                new ToolParameter("anger_faction", "string", "Only to capture a pawn of a faction that is not hostile: that faction's name, accepting that it will be angered", Required: false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            arguments.TryText("colonist", out string colonist);
            arguments.TryText("anger_faction", out string angerFaction);
            if (arguments.TryInt("x", out int x) && arguments.TryInt("z", out int z))
                return new Made(new CapturePawn(new PawnAtCell(x, z), colonist, angerFaction));
            if (arguments.TryText("label", out string label))
                return new Made(new CapturePawn(new PawnNamed(label), colonist, angerFaction));
            return new WrongArguments("needs label, or integer x and z, of a downed pawn");
        }

        private static LineReading ReadLine(string[] words)
        {
            var values = new Dictionary<string, string>();
            int angering = Array.FindIndex(words, word => word.Equals("angering", StringComparison.OrdinalIgnoreCase));
            if (angering >= 0)
            {
                values["anger_faction"] = string.Join(" ", words[(angering + 1)..]);
                words = words[..angering];
            }
            int by = Array.FindLastIndex(words, word => word.Equals("by", StringComparison.OrdinalIgnoreCase));
            if (by >= 0)
            {
                values["colonist"] = string.Join(" ", words[(by + 1)..]);
                words = words[..by];
            }
            if (words.Length == 2 && IsNumber(words[0]) && IsNumber(words[1]))
            {
                values["x"] = words[0];
                values["z"] = words[1];
            }
            else if (words.Length > 0)
            {
                values["label"] = string.Join(" ", words);
            }
            else
            {
                return new LineNotRead(Help);
            }
            return new WordsByName(values);
        }

        private static bool IsNumber(string word)
        {
            return int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
        }
    }
}
