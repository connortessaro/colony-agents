namespace ColonyAgents.Core
{
    public sealed record DeconstructBuildings(CellRectangle Cells) : ColonistAction
    {
        public override string Line => "deconstruct " + Cells.Words;
        public override bool StartsJob => false;
    }

    public static class DeconstructTool
    {
        private const string Help = "deconstruct needs a cell or a rectangle: deconstruct <x> <z>, or deconstruct <x> <z> <x2> <z2>";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "deconstruct",
            "Take down a finished building: the one at cell x,z, or every colony building in the rectangle from x,z to x2,z2 (at most " + DeconstructRules.MostBuildingsAtOnce + "). Colonists with Construction work tear it down and get back part of the materials. Natural rock is mined with designate instead.",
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
            return new Made(new DeconstructBuildings(cells));
        }
    }
}
