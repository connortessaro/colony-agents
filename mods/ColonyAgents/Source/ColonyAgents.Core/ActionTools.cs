using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public static class ActionTools
    {
        public const string KnownNames = "goto, haul, eat, rest, flee, hunt, designate, build, zone, bill, work, keep_going, draft, undraft, attack, take_shelter, say, equip, wear, allow";

        private sealed record Parameter(string Name, string Type, string Description, bool Required = true);

        private sealed record Tool(string Name, string Description, Parameter[] Parameters);

        private static readonly Parameter X = new Parameter("x", "integer", "Cell x");
        private static readonly Parameter Z = new Parameter("z", "integer", "Cell z");
        private static readonly Parameter Thought = new Parameter("thought", "string", "My thought now: one first-person sentence");
        private static readonly Parameter Plan = new Parameter("plan", "string", "My whole new plan note, at most " + PlanNote.MostCharacters + " characters", false);
        private static readonly Parameter AboutMe = new Parameter("about_me", "string", "My whole new text about me, at most " + IdentityText.MostCharacters + " characters", false);

        private static readonly Tool[] All =
        {
            new Tool("goto", "Walk to a cell.", new[] { X, Z }),
            new Tool("haul", "Pick up the item with this label at this cell and carry it to storage.",
                new[] { new Parameter("label", "string", "The item label, exactly as written in the text"), X, Z }),
            new Tool("eat", "Eat the best food you can reach.", new Parameter[0]),
            new Tool("rest", "Go to bed, or lie down on the ground.", new Parameter[0]),
            new Tool("flee", "Run away from the hostile creatures you can see.", new Parameter[0]),
            new Tool("hunt", "Hunt a wild animal you can see. Needs a ranged weapon in your hands and ammo for it in your inventory, or the hunt ends without a shot.",
                new[] { new Parameter("label", "string", "The animal label, exactly as written in the text") }),
            new Tool("designate", "Mark a tree to chop, a ripe plant to harvest, a wild animal to hunt or rock to mine at a cell. Your job goes on; colonists do the work later.",
                new[] { new Parameter("work", "string", "chop, harvest, hunt or mine"), X, Z }),
            new Tool("build", "Place a building at a cell. Wood it needs: campfire 20, wall 5, door 25; spots need none. A sleeping_spot also covers the cell north of x,z. Colonists build it later.",
                new[] { new Parameter("what", "string", "campfire, crafting_spot, sleeping_spot, butcher_spot, wall or door"), X, Z }),
            new Tool("zone", "Make a zone over the rectangle from cell x,z to x2,z2, at most 144 cells. Growing needs fertile soil.",
                new[] { new Parameter("kind", "string", "stockpile or growing"), X, Z, new Parameter("x2", "integer", "Corner x"), new Parameter("z2", "integer", "Corner z") }),
            new Tool("bill", "Queue a recipe once at a bench, as listed under Recipes at benches. Colonists make it later.",
                new[] { new Parameter("recipe", "string", "The recipe"), new Parameter("bench", "string", "The bench label") }),
            new Tool("work", "Set the priority of a work type listed under your work priorities.",
                new[] { new Parameter("type", "string", "The work type"), new Parameter("priority", "integer", "1 first to 4 last, 0 off") }),
            new Tool("keep_going", "Do nothing new. Your normal routine continues.", new Parameter[0]),
            new Tool("draft", "Draft yourself. Drafted, you stand still unless you choose an action; undraft gives control back to your routine.", new Parameter[0]),
            new Tool("undraft", "Stop being drafted. Your normal routine takes over again.", new Parameter[0]),
            new Tool("attack", "Attack a hostile or wild creature you can see. Shoots if your ranged weapon has ammo, else melee. Drafts you.",
                new[] { new Parameter("label", "string", "The creature label, exactly as written in the text") }),
            new Tool("take_shelter", "Walk to the nearest cell in a roofed room, out of the open. If drafted, you stay there.", new Parameter[0]),
            new Tool("say", "Say something out loud to another colonist on your map, at most " + (int)SpeechRules.MostCellsAway + " cells away. They read it in their next turn. Your job goes on.",
                new[] { new Parameter("to", "string", "The colonist's name"), new Parameter("text", "string", "What you say, at most " + SpeechRules.MostCharacters + " characters") }),
            new Tool("equip", "Walk to a weapon on the map that you have seen and take it in your hands; the weapon you hold now is dropped. A ranged weapon also needs ammo for it in your inventory before hunt or attack can shoot with it.",
                new[] { new Parameter("label", "string", "The weapon label, exactly as written in the text") }),
            new Tool("wear", "Walk to a piece of clothing or armor on the map that you have seen and put it on; anything worn in the same place is taken off.",
                new[] { new Parameter("label", "string", "The clothing label, exactly as written in the text") }),
            new Tool("allow", "Allow a forbidden item with this label everywhere on your map, so colonists may take it. Your job goes on.",
                new[] { new Parameter("label", "string", "The item label, exactly as written in the text") }),
        };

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
            foreach (Parameter parameter in WithRiders(tool.Parameters))
            {
                properties[parameter.Name] = new JsonObject
                {
                    ["type"] = parameter.Type,
                    ["description"] = parameter.Description,
                };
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

        private static IEnumerable<Parameter> WithRiders(Parameter[] parameters)
        {
            yield return Thought;
            foreach (Parameter parameter in parameters)
                yield return parameter;
            yield return Plan;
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
