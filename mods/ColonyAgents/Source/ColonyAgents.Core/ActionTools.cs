using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public static class ActionTools
    {
        public const string KnownNames = "goto, haul, eat, rest, flee, hunt, designate, note, keep_going";

        private sealed record Parameter(string Name, string Type, string Description);

        private sealed record Tool(string Name, string Description, Parameter[] Parameters);

        private static readonly Parameter X = new Parameter("x", "integer", "Cell x");
        private static readonly Parameter Z = new Parameter("z", "integer", "Cell z");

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
            new Tool("note", "Replace your plan note with this text. You see it every turn. At most " + PlanNote.MostCharacters + " characters.",
                new[] { new Parameter("text", "string", "Your whole new plan") }),
            new Tool("keep_going", "Do nothing new. Your normal routine continues.", new Parameter[0]),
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
            foreach (Parameter parameter in tool.Parameters)
            {
                properties[parameter.Name] = new JsonObject
                {
                    ["type"] = parameter.Type,
                    ["description"] = parameter.Description,
                };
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

        public static IReadOnlyList<string> Names()
        {
            var names = new List<string>();
            foreach (Tool tool in All)
                names.Add(tool.Name);
            return names;
        }
    }
}
