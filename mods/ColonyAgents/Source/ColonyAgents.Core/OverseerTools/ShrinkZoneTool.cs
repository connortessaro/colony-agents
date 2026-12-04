namespace ColonyAgents.Core
{
    public sealed record ShrinkZone(string Zone, int FromX, int FromZ, int ToX, int ToZ) : ColonistAction
    {
        public override string Line => "shrink_zone " + FromX + " " + FromZ + " " + ToX + " " + ToZ + " " + Zone;
        public override bool StartsJob => false;
    }

    public static class ShrinkZoneTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "shrink_zone",
            "Remove the cells of a zone that lie in the rectangle from cell x,z to x2,z2. A zone left with no cells is gone.",
            new[]
            {
                CellParameters.X,
                CellParameters.Z,
                new ToolParameter("x2", "integer", "Corner x"),
                new ToolParameter("z2", "integer", "Corner z"),
                new ToolParameter("zone", "string", "The zone label, as listed under Zones"),
            },
            Make)
        {
            TextHelp = "shrink_zone needs four numbers and a zone: shrink_zone <x> <z> <x2> <z2> <zone>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("zone", out string zone)
                || !arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z) || !arguments.TryInt("x2", out int x2) || !arguments.TryInt("z2", out int z2))
                return new WrongArguments("needs a zone label and integer x, z, x2 and z2");
            return new Made(new ShrinkZone(zone, x, z, x2, z2));
        }
    }
}
