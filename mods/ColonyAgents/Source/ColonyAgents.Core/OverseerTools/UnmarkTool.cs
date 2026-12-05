namespace ColonyAgents.Core
{
    public sealed record Unmark(CellRectangle Cells) : ColonistAction
    {
        public override string Line => "unmark " + Cells.Words;
        public override bool StartsJob => false;
    }

    public static class UnmarkTool
    {
        private const string Help = "unmark needs a cell or a rectangle: unmark <x> <z>, or unmark <x> <z> <x2> <z2>";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "unmark",
            "Remove every mark at cell x,z, or in the rectangle from x,z to x2,z2: chop, harvest, hunt, mine and deconstruct. Colonists stop that work there.",
            CellRectangle.Parameters,
            Make)
        {
            TextHelp = Help,
            ReadLine = words => CellRectangle.ReadLine(words, Help),
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!CellRectangle.TryMake(arguments, out CellRectangle cells))
                return new WrongArguments("needs integer x and z, and both x2 and z2 for a rectangle");
            return new Made(new Unmark(cells));
        }
    }
}
