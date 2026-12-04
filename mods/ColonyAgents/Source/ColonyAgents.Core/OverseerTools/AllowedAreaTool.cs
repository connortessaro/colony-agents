namespace ColonyAgents.Core
{
    public sealed record AddToAllowedArea(string Area, int FromX, int FromZ, int ToX, int ToZ) : ColonistAction
    {
        public override string Line => "allowed_area " + FromX + " " + FromZ + " " + ToX + " " + ToZ + " " + Area;
        public override bool StartsJob => false;
    }

    public static class AllowedAreaTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "allowed_area",
            "Add the rectangle from cell x,z to x2,z2 to the allowed area of that name, making the area if there is none; Home is the home area. The game allows " + AreaRules.MostAllowedAreas + " allowed areas besides Home. Keep colonists inside one with restrict.",
            new[]
            {
                CellParameters.X,
                CellParameters.Z,
                new ToolParameter("x2", "integer", "Corner x"),
                new ToolParameter("z2", "integer", "Corner z"),
                new ToolParameter("area", "string", "The area's name, as listed under Areas, or a new name"),
            },
            Make)
        {
            TextHelp = "allowed_area needs four numbers and an area: allowed_area <x> <z> <x2> <z2> <area>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("area", out string area)
                || !arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z) || !arguments.TryInt("x2", out int x2) || !arguments.TryInt("z2", out int z2))
                return new WrongArguments("needs an area name and integer x, z, x2 and z2");
            return new Made(new AddToAllowedArea(area, x, z, x2, z2));
        }
    }
}
