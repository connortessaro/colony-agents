using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public static class ActionTools
    {
        private sealed record Parameter(string Name, string Type, string Description, bool Required = true);

        private sealed record Tool(string Name, string Description, Parameter[] Parameters, bool Personal = false);

        private static readonly Parameter X = new Parameter("x", "integer", "Cell x");
        private static readonly Parameter HuntLabel = new Parameter("label", "string", "For hunt only: the animal's label, exactly as written in the text", Required: false);
        private static readonly Parameter Z = new Parameter("z", "integer", "Cell z");
        private static readonly Parameter Thought = new Parameter("thought", "string", "");
        private static readonly Parameter Plan = new Parameter("plan", "string", "", false);
        private static readonly Parameter AboutMe = new Parameter("about_me", "string", "", false);

        private static readonly Tool[] All =
        {
            new Tool("goto", "Walk to a cell.", new[] { X, Z }, Personal: true),
            new Tool("haul", "Carry the item with this label at this cell to storage.",
                new[] { new Parameter("label", "string", "The item label, exactly as written in the text"), X, Z }, Personal: true),
            new Tool("eat", "Eat the best food you can reach.", new Parameter[0], Personal: true),
            new Tool("rest", "Go to bed, or lie down on the ground.", new Parameter[0], Personal: true),
            new Tool("flee", "Run away from the hostile creatures you can see.", new Parameter[0], Personal: true),
            new Tool("hunt", "Hunt a wild animal you can see. Needs a ranged weapon in your hands and ammo for it in your inventory, or the hunt ends without a shot.",
                new[] { new Parameter("label", "string", "The animal label, exactly as written in the text") }, Personal: true),
            new Tool("designate", "Mark at a cell: chop a tree, harvest a ripe plant, hunt a wild animal or mine rock. Your job goes on; colonists do the work later.",
                new[] { new Parameter("work", "string", "chop, harvest, hunt or mine"), HuntLabel, X, Z }),
            new Tool("build", "Place a building at a cell; colonists build later. Wood: campfire 20, wall 5, door 25, spots none. A sleeping_spot also covers the cell north of x,z.",
                new[] { new Parameter("what", "string", "campfire, crafting_spot, sleeping_spot, butcher_spot, wall or door"), X, Z }),
            new Tool("zone", "Make a zone over the rectangle from cell x,z to x2,z2, at most 144 cells. Growing needs fertile soil.",
                new[] { new Parameter("kind", "string", "stockpile or growing"), X, Z, new Parameter("x2", "integer", "Corner x"), new Parameter("z2", "integer", "Corner z") }),
            new Tool("bill", "Queue a recipe once at a bench, as listed under Recipes at benches. Colonists make it later.",
                new[] { new Parameter("recipe", "string", "The recipe"), new Parameter("bench", "string", "The bench label") }),
            new Tool("work", "Set the priority of a work type listed under your work priorities.",
                new[] { new Parameter("type", "string", "The work type"), new Parameter("priority", "integer", "1 first to 4 last, 0 off") }),
            new Tool("keep_going", "Do nothing new. Your normal routine continues.", new Parameter[0], Personal: true),
            new Tool("draft", "Draft yourself. Drafted, you stand still unless you choose an action; undraft gives control back to your routine.", new Parameter[0]),
            new Tool("undraft", "Stop being drafted. Your normal routine takes over again.", new Parameter[0]),
            new Tool("attack", "Attack a hostile or wild creature you can see. Shoots if your ranged weapon has ammo, else melee. Drafts you.",
                new[] { new Parameter("label", "string", "The creature label, exactly as written in the text") }),
            new Tool("take_shelter", "Walk to the nearest cell in a roofed room, out of the open. If drafted, you stay there.", new Parameter[0]),
            new Tool("say", "Say something to another colonist on your map, within " + (int)SpeechRules.MostCellsAway + " cells. They read it next turn. Your job goes on.",
                new[] { new Parameter("to", "string", "The colonist's name"), new Parameter("text", "string", "What you say, at most " + SpeechRules.MostCharacters + " characters") }),
            new Tool("equip", "Walk to a weapon on the map you have seen, take it in your hands and drop the weapon you hold. Hunt or attack shoot a ranged weapon only with ammo for it in your inventory.",
                new[] { new Parameter("label", "string", "The weapon label, exactly as written in the text") }),
            new Tool("wear", "Walk to a piece of clothing or armor on the map that you have seen and put it on; anything worn in the same place is taken off.",
                new[] { new Parameter("label", "string", "The clothing label, exactly as written in the text") }),
            new Tool("look_soil", "Find the best fertile soil near you for a growing zone. Your job goes on.", new Parameter[0]),
            new Tool("start_farm", "Start the colony's farm: a growing zone of rice on the best fertile soil near you, sown by the colonist best at Plants. Your job goes on.", new Parameter[0]),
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
            new Tool("designate", "Mark at a cell: chop a tree, harvest a ripe plant, hunt a wild animal or mine rock. Colonists with the matching work do it.",
                new[] { new Parameter("work", "string", "chop, harvest, hunt or mine"), HuntLabel, X, Z }),
            new Tool("bill", "Set a standing bill at a bench, as listed under Recipes at benches. Colonists with the matching work make the recipe whenever the colony has fewer than keep of what it makes, and it waits while ingredients are missing. A recipe whose product the game cannot count, such as butchering, runs forever. A bill for the same recipe at the same bench changes its keep.",
                new[] { new Parameter("recipe", "string", "The recipe"), new Parameter("bench", "string", "The bench label"), new Parameter("keep", "integer", "How many of the product to keep in stock") }),
            new Tool("set_work", "Set one colonist's priority for a work type. Colonists do the work with the lowest number first; 0 means they never do it.",
                new[] { new Parameter("colonist", "string", "The colonist's name"), new Parameter("type", "string", "The work type"), new Parameter("priority", "integer", "1 first to 4 last, 0 off") }),
            new Tool("wait", "Give no new orders now; the colony goes on as it is.", new Parameter[0]),
        };

        public static JsonArray BuildOverseer()
        {
            var tools = new JsonArray();
            foreach (Tool tool in OverseerAll)
                tools.Add(BuildTool(tool, false));
            return tools;
        }

        public static IReadOnlyList<string> OverseerNames()
        {
            return OverseerAll.Select(tool => tool.Name).ToList();
        }

        public static JsonArray Build(bool personalActionsOnly = false, IReadOnlyList<string>? offeredNames = null, bool withUnlocks = false)
        {
            var tools = new JsonArray();
            foreach (Tool tool in ChosenTools(personalActionsOnly, offeredNames))
                tools.Add(BuildTool(tool, withUnlocks));
            return tools;
        }

        private static IEnumerable<Tool> ChosenTools(bool personalActionsOnly, IReadOnlyList<string>? offeredNames)
        {
            if (offeredNames == null)
            {
                foreach (Tool tool in All)
                {
                    if (!personalActionsOnly || IsPersonalAction(tool.Name))
                        yield return tool;
                }
                yield break;
            }
            foreach (string name in offeredNames)
            {
                Tool? tool = All.FirstOrDefault(candidate => candidate.Name == name);
                if (tool != null && (!personalActionsOnly || IsPersonalAction(name)))
                    yield return tool;
            }
        }

        private static JsonObject BuildTool(Tool tool, bool withUnlocks)
        {
            string unlocks = withUnlocks ? OfferedTools.Unlocks(tool.Name) : "";
            string description = unlocks.Length > 0 ? tool.Description + " " + unlocks : tool.Description;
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
                    ["description"] = description,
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

        public static bool IsPersonalAction(string name)
        {
            return All.Any(tool => tool.Name == name && tool.Personal);
        }

        public static bool IsKnownTool(string name)
        {
            return All.Any(tool => tool.Name == name);
        }
    }
}
