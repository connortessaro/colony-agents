using System;
using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record SetAccepts(string Stockpile, StorageRule Rule, string What) : ColonistAction
    {
        public override string Line => "accept " + StorageRules.Word(Rule) + " " + What + " in " + Stockpile;
        public override bool StartsJob => false;
    }

    public static class AcceptTool
    {
        private const string Help = "accept needs a rule, what, and a stockpile: accept <only|allow|disallow> <what> in <stockpile>";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "accept",
            "Set what a stockpile accepts. only: it accepts just this; allow: it accepts this too; disallow: it stops accepting this. what is a category (foods, meals, raw food, manufactured, raw resources, items, weapons, apparel, chunks, corpses), one item such as simple meal or wood, or everything.",
            new[]
            {
                new ToolParameter("stockpile", "string", "The stockpile label, as listed under Zones"),
                new ToolParameter("rule", "string", "only, allow or disallow"),
                new ToolParameter("what", "string", "A category, an item label, or everything"),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = words => ReadRuleWhatIn(words, Help, "stockpile"),
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("stockpile", out string stockpile) || !arguments.TryText("what", out string what)
                || !arguments.TryText("rule", out string ruleWord) || !StorageRules.TryReadRule(ruleWord, out StorageRule rule))
                return new WrongArguments("needs a stockpile, a rule (only, allow or disallow) and what");
            return new Made(new SetAccepts(stockpile, rule, what));
        }

        public static LineReading ReadRuleWhatIn(string[] words, string help, string place)
        {
            int inWord = Array.FindLastIndex(words, word => word.Equals("in", StringComparison.OrdinalIgnoreCase));
            if (inWord < 2 || inWord == words.Length - 1)
                return new LineNotRead(help);
            return new WordsByName(new Dictionary<string, string>
            {
                ["rule"] = words[0],
                ["what"] = string.Join(" ", words[1..inWord]),
                [place] = string.Join(" ", words[(inWord + 1)..]),
            });
        }
    }
}
