namespace ColonyAgents.Core
{
    public sealed record ChangeApparelPolicy(string Policy, StorageRule Rule, string What) : ColonistAction
    {
        public override string Line => "apparel_policy " + StorageRules.Word(Rule) + " " + What + " in " + Policy;
        public override bool StartsJob => false;
    }

    public static class ApparelPolicyTool
    {
        private const string Help = "apparel_policy needs a rule, what, and a policy: apparel_policy <only|allow|disallow> <what> in <policy>";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "apparel_policy",
            "Change what an apparel policy lets colonists wear, making the policy if none has that name. only: it allows just this, and keeps the utility and load-bearing gear it allowed; allow: it allows this too; disallow: it stops allowing this. what is an apparel category such as headgear, one item such as parka, or everything.",
            new[]
            {
                new ToolParameter("policy", "string", "The apparel policy's name, as listed under Clothing, or a new name"),
                new ToolParameter("rule", "string", "only, allow or disallow"),
                new ToolParameter("what", "string", "An apparel category, an apparel item label, or everything"),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = words => AcceptTool.ReadRuleWhatIn(words, Help, "policy"),
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("policy", out string policy) || !arguments.TryText("what", out string what)
                || !arguments.TryText("rule", out string ruleWord) || !StorageRules.TryReadRule(ruleWord, out StorageRule rule))
                return new WrongArguments("needs a policy, a rule (only, allow or disallow) and what");
            return new Made(new ChangeApparelPolicy(policy, rule, what));
        }
    }
}
