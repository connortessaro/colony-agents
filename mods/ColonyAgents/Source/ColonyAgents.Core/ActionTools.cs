using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public static class ActionTools
    {
        private sealed record Parameter(string Name, string Type, string Description, bool Required = true);

        private sealed record Tool(string Name, string Description, Parameter[] Parameters);

        private static readonly Parameter X = new Parameter("x", "integer", "Cell x");
        private static readonly Parameter HuntLabel = new Parameter("label", "string", "For hunt only: the animal's label, exactly as written in the text", Required: false);
        private static readonly Parameter Z = new Parameter("z", "integer", "Cell z");
        private static readonly Parameter Thought = new Parameter("thought", "string", "");
        private static readonly Parameter Plan = new Parameter("plan", "string", "", false);
        private static readonly Parameter AboutMe = new Parameter("about_me", "string", "", false);

        private static readonly Tool[] All =
        {
            new Tool("eat", "Eat the best food you can reach.", new Parameter[0]),
            new Tool("rest", "Go to bed, or lie down on the ground.", new Parameter[0]),
            new Tool("flee", "Run away from the hostile creatures you can see.", new Parameter[0]),
            new Tool("take_shelter", "Walk to the nearest cell in a roofed room, out of the open. If drafted, you stay there.", new Parameter[0]),
            new Tool("attack", "Attack a hostile or wild creature you can see. Shoots if your ranged weapon has ammo, else melee. Drafts you.",
                new[] { new Parameter("label", "string", "The creature label, exactly as written in the text") }),
            new Tool("undraft", "Stop being drafted. Your normal routine takes over again.", new Parameter[0]),
            new Tool("say", "Say something to another colonist on your map, within " + (int)SpeechRules.MostCellsAway + " cells. They read it next turn. Your job goes on.",
                new[] { new Parameter("to", "string", "The colonist's name"), new Parameter("text", "string", "What you say, at most " + SpeechRules.MostCharacters + " characters") }),
            new Tool("equip", "Walk to a weapon on the map you have seen, take it in your hands and drop the weapon you hold. Attack shoots a ranged weapon only with ammo for it in your inventory.",
                new[] { new Parameter("label", "string", "The weapon label, exactly as written in the text") }),
            new Tool("wear", "Walk to a piece of clothing or armor on the map that you have seen and put it on; anything worn in the same place is taken off.",
                new[] { new Parameter("label", "string", "The clothing label, exactly as written in the text") }),
            new Tool("keep_going", "Do nothing new. Your normal routine continues.", new Parameter[0]),
        };

        private static readonly Parameter ZoneKindParameter = new Parameter("kind", "string", "stockpile or growing");
        private static readonly Parameter ZoneX2 = new Parameter("x2", "integer", "Corner x");
        private static readonly Parameter ZoneZ2 = new Parameter("z2", "integer", "Corner z");

        private static readonly Tool[] OverseerAll =
        {
            new Tool("zone", "Make a zone over the rectangle from cell x,z to x2,z2, at most 144 cells. A stockpile holds items; a growing zone needs fertile soil, and colonists with Growing work sow it.",
                new[] { ZoneKindParameter, X, Z, ZoneX2, ZoneZ2 }),
            new Tool("start_farm", "Start the colony's farm: a growing zone of rice on the best fertile soil listed, and the colonist best at Plants gets Growing work first.", new Parameter[0]),
            new Tool("build", "Place a building at a cell; colonists with Construction work build it. Wood: campfire 20, wall 5, door 25, spots none. A sleeping_spot also covers the cell north of x,z.",
                new[] { new Parameter("what", "string", "campfire, crafting_spot, sleeping_spot, butcher_spot, wall or door"), X, Z }),
            new Tool("build_room", "Lay out one closed room in one order: wall blueprints on every cell around the inner area and one door, in a material the colony has. "
                + "x,z is the room's corner with the lowest x and z; the walls run from (x,z) to (x+width+1,z+depth+1) and the inner cells from (x+1,z+1) to (x+width,z+depth). "
                + "Walls and doors already there are kept. Colonists with Construction work build it; once it is closed, the game marks its roof and they build that too. "
                + "Wood: a 3x3 room needs 15 walls and a door, 100 wood.",
                new[]
                {
                    new Parameter("x", "integer", "x of the room's corner wall with the lowest x and z"),
                    new Parameter("z", "integer", "z of that corner wall"),
                    new Parameter("width", "integer", "Inner cells along x, " + RoomRules.SmallestInnerSide + " to " + RoomRules.LargestInnerSide),
                    new Parameter("depth", "integer", "Inner cells along z, " + RoomRules.SmallestInnerSide + " to " + RoomRules.LargestInnerSide),
                }),
            new Tool("designate", "Mark at a cell: chop a tree, harvest a ripe plant, hunt a wild animal or mine rock. Colonists with the matching work do it.",
                new[] { new Parameter("work", "string", "chop, harvest, hunt or mine"), HuntLabel, X, Z }),
            new Tool("bill", "Set a standing bill at a bench, as listed under Recipes at benches. Colonists with the matching work make the recipe whenever the colony has fewer than keep of what it makes, and it waits while ingredients are missing. A recipe whose product the game cannot count, such as butchering, runs forever. A bill for the same recipe at the same bench changes its keep, and keep 0 stops and removes it.",
                new[] { new Parameter("recipe", "string", "The recipe"), new Parameter("bench", "string", "The bench label"), new Parameter("keep", "integer", "How many of the product to keep in stock; 0 stops the bill") }),
            new Tool("set_work", "Set one colonist's priority for a work type. Colonists do the work with the lowest number first; 0 means they never do it.",
                new[] { new Parameter("colonist", "string", "The colonist's name"), new Parameter("type", "string", "The work type"), new Parameter("priority", "integer", "1 first to 4 last, 0 off") }),
            new Tool("defend", "Draft every colonist who can fight and is not down, and send them all to cell x,z to fight there together. Drafted colonists do no work; they stay drafted until stand_down or until no hostile is left on the map.",
                new[] { X, Z }),
            new Tool("stand_down", "Undraft the colonists drafted by defend; they go back to their work.", new Parameter[0]),
            new Tool("arm", "Send one colonist to a weapon lying on the home map, as listed under Weapons lying on the home map, to equip it; the weapon they hold is dropped. A gun shoots only with ammo for it carried, so the colonist also picks up ammo for a gun when it lies on the map.",
                new[] { new Parameter("colonist", "string", "The colonist's name"), new Parameter("weapon", "string", "The weapon label, exactly as written in the text") }),
            new Tool("wait", "Give no new orders now; the colony goes on as it is.", new Parameter[0]),
        };

        public static JsonArray BuildOverseer()
        {
            var tools = new JsonArray();
            foreach (Tool tool in OverseerAll)
                tools.Add(BuildTool(tool));
            return tools;
        }

        public static IReadOnlyList<string> OverseerNames()
        {
            return OverseerAll.Select(tool => tool.Name).ToList();
        }

        public static JsonArray Build()
        {
            var tools = new JsonArray();
            foreach (Tool tool in All)
                tools.Add(BuildTool(tool));
            return tools;
        }

        private static JsonObject BuildTool(Tool tool)
        {
            var properties = new JsonObject();
            var required = new JsonArray();
            foreach (Parameter parameter in WithRiders(tool))
            {
                var property = new JsonObject { ["type"] = parameter.Type };
                if (parameter.Description.Length > 0)
                    property["description"] = parameter.Description;
                properties[parameter.Name] = property;
                if (parameter.Required)
                    required.Add(parameter.Name);
            }
            return new JsonObject
            {
                ["type"] = "function",
                ["function"] = new JsonObject
                {
                    ["name"] = tool.Name,
                    ["description"] = tool.Description,
                    ["parameters"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = properties,
                        ["required"] = required,
                    },
                },
            };
        }

        private static IEnumerable<Parameter> WithRiders(Tool tool)
        {
            yield return Thought;
            foreach (Parameter parameter in tool.Parameters)
                yield return parameter;
            yield return Plan;
            if (tool.Name == "keep_going")
                yield return AboutMe;
        }

        public static IReadOnlyList<string> Names()
        {
            var names = new List<string>();
            foreach (Tool tool in All)
                names.Add(tool.Name);
            return names;
        }
    }
}
