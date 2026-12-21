namespace ColonyAgents.Core
{
    public sealed record TakeCoverAt(int CellX, int CellZ) : ColonistAction
    {
        public override string Line => "take_cover_at " + CellX + " " + CellZ;
        public override bool StartsJob => true;
        public override bool Drafts => true;
    }

    public static class TakeCoverAtTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "take_cover_at",
            "Draft yourself and move behind cover listed under In sight, such as sandbags, a wall, a rock or a tree, within " + CoverRules.SearchRadius + " cells of cell x,z, on the side away from the nearest hostile, so fewer shots hit you while you fight. With no cover in sight, attack or retreat instead. You stay drafted until you undraft.",
            new[]
            {
                new ToolParameter("x", "integer", "Cell x of the spot to fight from"),
                new ToolParameter("z", "integer", "Cell z of the spot to fight from"),
            },
            Make)
        {
            TextHelp = "take_cover_at needs a cell: take_cover_at <x> <z>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return new WrongArguments("needs integer x and z, the cell to take cover near");
            return new Made(new TakeCoverAt(x, z));
        }
    }
}
