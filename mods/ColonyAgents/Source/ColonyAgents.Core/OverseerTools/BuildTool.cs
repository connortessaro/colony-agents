namespace ColonyAgents.Core
{
    public enum BuildingKind { Campfire, CraftingSpot, SleepingSpot, ButcherSpot, Wall, Door }

    public sealed record PlaceBuilding(BuildingKind What, int CellX, int CellZ) : ColonistAction
    {
        public override string Line => "build " + BuildRules.Word(What) + " " + CellX + " " + CellZ;
        public override bool StartsJob => false;
    }

    public static class BuildTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "build",
            "Place a building at a cell; colonists with Construction work build it. Wood: campfire 20, wall 5, door 25, spots none. A sleeping_spot also covers the cell north of x,z.",
            new[] { new ToolParameter("what", "string", "campfire, crafting_spot, sleeping_spot, butcher_spot, wall or door"), CellParameters.X, CellParameters.Z },
            Make)
        {
            TextHelp = "build needs what and two numbers: build <campfire|crafting_spot|sleeping_spot|butcher_spot|wall|door> <x> <z>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("what", out string whatWord) || !BuildRules.TryReadKind(whatWord, out BuildingKind what) || !arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return new WrongArguments("needs what (" + BuildRules.KnownWords + ") and integer x and z");
            return new Made(new PlaceBuilding(what, x, z));
        }
    }
}
