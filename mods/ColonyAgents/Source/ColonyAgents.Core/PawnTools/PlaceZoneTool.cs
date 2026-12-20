using System;

namespace ColonyAgents.Core
{
    public sealed record PlaceZone(ZoneKind Kind, int FromX, int FromZ, int ToX, int ToZ) : ColonistAction
    {
        public override string Line => "place_zone " + ZoneRules.Word(Kind) + " " + FromX + " " + FromZ + " " + ToX + " " + ToZ;

        public static PlaceZone Spanning(ZoneKind kind, int x, int z, int x2, int z2)
        {
            return new PlaceZone(kind, Math.Min(x, x2), Math.Min(z, z2), Math.Max(x, x2), Math.Max(z, z2));
        }
    }

    public static class PlaceZoneTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "place_zone",
            "Make a zone over the rectangle from cell (x,z) to cell (x2,z2), at most " + ZoneRules.MostCells + " cells. A stockpile holds items, and colonists haul there. A growing zone needs fertile soil, and colonists with Growing work sow it. Cells that cannot be in the zone are left out and named. Your current job goes on.",
            new[]
            {
                new ToolParameter("kind", "string", ZoneRules.KindsToPlace),
                new ToolParameter("x", "integer", "Corner cell x"),
                new ToolParameter("z", "integer", "Corner cell z"),
                new ToolParameter("x2", "integer", "Opposite corner cell x"),
                new ToolParameter("z2", "integer", "Opposite corner cell z"),
            },
            Make)
        {
            TextHelp = "place_zone needs a kind and two corner cells: place_zone <stockpile|growing> <x> <z> <x2> <z2>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("kind", out string word) || !ZoneRules.TryReadKind(word, out ZoneKind kind)
                || !arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z)
                || !arguments.TryInt("x2", out int x2) || !arguments.TryInt("z2", out int z2))
                return new WrongArguments("needs kind as " + ZoneRules.KindsToPlace + ", and integer x, z, x2 and z2");
            return new Made(PlaceZone.Spanning(kind, x, z, x2, z2));
        }
    }
}
