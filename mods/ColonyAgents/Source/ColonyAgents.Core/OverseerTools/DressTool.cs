namespace ColonyAgents.Core
{
    public sealed record DressColonist(string Colonist, string Policy) : ColonistAction
    {
        public override string Line => "dress " + Colonist + " " + Policy;
        public override bool StartsJob => false;
    }

    public static class DressTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "dress",
            "Make a colonist, or all colonists, follow an apparel policy listed under Clothing. When idle they put on the best apparel it allows from the stockpiles and take off what it forbids.",
            new[]
            {
                new ToolParameter("colonist", "string", "The colonist's name, or all"),
                new ToolParameter("policy", "string", "The apparel policy's name, as listed under Clothing"),
            },
            Make)
        {
            TextHelp = "dress needs a colonist or all and a policy: dress <colonist> <policy>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("colonist", out string colonist) || !arguments.TryText("policy", out string policy))
                return new WrongArguments("needs a colonist or all, and an apparel policy name");
            return new Made(new DressColonist(colonist, policy));
        }
    }
}
