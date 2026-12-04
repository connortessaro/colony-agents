namespace ColonyAgents.Core
{
    public enum ZoneKind { Stockpile, Growing }

    public sealed record PlaceZone(ZoneKind Kind, int FromX, int FromZ, int ToX, int ToZ) : ColonistAction
    {
        public override string Line => "zone " + ZoneRules.Word(Kind) + " " + FromX + " " + FromZ + " " + ToX + " " + ToZ;
        public override bool StartsJob => false;
    }

    public static class ZoneTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "zone",
            "Make a zone over the rectangle from cell x,z to x2,z2, at most 144 cells. A stockpile holds items; a growing zone needs fertile soil, and colonists with Growing work sow it.",
            new[]
            {
                new ToolParameter("kind", "string", "stockpile or growing"),
                CellParameters.X,
                CellParameters.Z,
                new ToolParameter("x2", "integer", "Corner x"),
                new ToolParameter("z2", "integer", "Corner z"),
            },
            Make)
        {
            TextHelp = "zone needs a kind and four numbers: zone <stockpile|growing> <x> <z> <x2> <z2>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("kind", out string kindWord) || !ZoneRules.TryReadKind(kindWord, out ZoneKind kind)
                || !arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z) || !arguments.TryInt("x2", out int x2) || !arguments.TryInt("z2", out int z2))
                return new WrongArguments("needs a kind (stockpile or growing) and integer x, z, x2 and z2");
            return new Made(new PlaceZone(kind, x, z, x2, z2));
        }
    }
}
