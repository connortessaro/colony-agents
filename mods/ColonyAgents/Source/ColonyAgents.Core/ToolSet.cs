using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public sealed class ToolSet
    {
        private static readonly ToolParameter Thought = new ToolParameter("thought", "string", "");
        private static readonly ToolParameter Plan = new ToolParameter("plan", "string", "", false);
        private static readonly ToolParameter AboutMe = new ToolParameter("about_me", "string", "", false);

        private readonly ToolDefinition[] tools;
        private readonly bool offersPlan;

        public ToolSet(ToolDefinition[] tools, bool offersPlan = true)
        {
            this.tools = tools;
            this.offersPlan = offersPlan;
            Names = tools.Select(tool => tool.Name).ToList();
        }

        public IReadOnlyList<string> Names { get; }

        public ToolSet Without(string name)
        {
            return new ToolSet(tools.Where(tool => tool.Name != name).ToArray(), offersPlan);
        }

        public ToolDefinition? Find(string name)
        {
            return tools.FirstOrDefault(tool => tool.Name == name);
        }

        public JsonArray Schema()
        {
            var schema = new JsonArray();
            foreach (ToolDefinition tool in tools)
                schema.Add(SchemaOf(tool));
            return schema;
        }

        private JsonObject SchemaOf(ToolDefinition tool)
        {
            var properties = new JsonObject();
            var required = new JsonArray();
            foreach (ToolParameter parameter in WithRiders(tool))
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

        private IEnumerable<ToolParameter> WithRiders(ToolDefinition tool)
        {
            yield return Thought;
            foreach (ToolParameter parameter in tool.Parameters)
                yield return parameter;
            if (offersPlan)
                yield return Plan;
            if (tool.AsksAboutMe)
                yield return AboutMe;
        }
    }
}
