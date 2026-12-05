namespace ColonyAgents.Core
{
    public sealed record InstallItem(int CellX, int CellZ, string Item) : ColonistAction
    {
        public override string Line => "install " + CellX + " " + CellZ + " " + Item;
        public override bool StartsJob => false;
    }

    public static class InstallTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "install",
            "Place an item listed under Waiting to be placed with install, such as a sculpture made at an art bench, at cell x,z; a colonist with Construction work carries it there and sets it up. Art makes a room more beautiful and impressive.",
            new[]
            {
                CellParameters.X,
                CellParameters.Z,
                new ToolParameter("item", "string", "The item's label, as listed under Waiting to be placed with install"),
            },
            Make);

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z) || !arguments.TryText("item", out string item))
                return new WrongArguments("needs integer x and z and item, the label of an item waiting to be placed");
            return new Made(new InstallItem(x, z, item));
        }
    }
}
