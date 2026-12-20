namespace ColonyAgents.Core
{
    public sealed record RetreatTo(int CellX, int CellZ) : ColonistAction
    {
        public override string Line => "retreat_to " + CellX + " " + CellZ;
        public override bool StartsJob => true;
        public override bool Drafts => true;
    }

    public static class RetreatToTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "retreat_to",
            "Draft yourself and walk to cell x,z now, such as back inside your walls or away from a fight you are losing. You stay drafted there until you undraft.",
            new[]
            {
                new ToolParameter("x", "integer", "Cell x to walk to"),
                new ToolParameter("z", "integer", "Cell z to walk to"),
            },
            Make)
        {
            TextHelp = "retreat_to needs a cell: retreat_to <x> <z>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return new WrongArguments("needs integer x and z, the cell to retreat to");
            return new Made(new RetreatTo(x, z));
        }
    }
}
