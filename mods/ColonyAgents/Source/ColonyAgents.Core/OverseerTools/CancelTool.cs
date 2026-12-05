namespace ColonyAgents.Core
{
    public sealed record CancelPlans(CellRectangle Cells) : ColonistAction
    {
        public override string Line => "cancel " + Cells.Words;
        public override bool StartsJob => false;
    }

    public static class CancelTool
    {
        private const string Help = "cancel needs a cell or a rectangle: cancel <x> <z>, or cancel <x> <z> <x2> <z2>";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "cancel",
            "Remove the colony's blueprints and unfinished frames at cell x,z, or in the rectangle from x,z to x2,z2, at once. Materials already brought to a frame drop on the ground.",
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
            return new Made(new CancelPlans(cells));
        }
    }
}
