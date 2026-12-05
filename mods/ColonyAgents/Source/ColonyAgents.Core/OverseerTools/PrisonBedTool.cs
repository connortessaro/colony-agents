namespace ColonyAgents.Core
{
    public sealed record MarkPrisonBed(int CellX, int CellZ, bool ForPrisoners) : ColonistAction
    {
        public override string Line => "prison_bed " + CellX + " " + CellZ + " " + (ForPrisoners ? "prisoners" : "colonists");
        public override bool StartsJob => false;
    }

    public static class PrisonBedTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "prison_bed",
            "Mark the built bed at cell x,z for prisoners or for colonists. A captured pawn is carried to a free prisoner bed and stays a prisoner there; the bed belongs in a closed room with a door, which then becomes a prison room. Only the first prison bed of a room needs marking: a bed built later in a prison room is a prison bed by itself.",
            new[]
            {
                CellParameters.X,
                CellParameters.Z,
                new ToolParameter("for", "string", "prisoners or colonists"),
            },
            Make)
        {
            TextHelp = "prison_bed needs a cell and who sleeps there: prison_bed <x> <z> <prisoners|colonists>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z) || !arguments.TryText("for", out string who))
                return new WrongArguments("needs integer x and z and for as prisoners or colonists");
            string word = who.ToLowerInvariant();
            if (word != "prisoners" && word != "colonists")
                return new WrongArguments("needs for as prisoners or colonists");
            return new Made(new MarkPrisonBed(x, z, word == "prisoners"));
        }
    }
}
