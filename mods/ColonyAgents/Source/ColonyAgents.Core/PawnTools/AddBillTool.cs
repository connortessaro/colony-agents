using System;
using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record AddBill(string Recipe, string Bench, int Keep = 0) : ColonyProject
    {
        public override string Line => "add_bill " + Recipe + " at " + Bench + (Keep > 0 ? " keep " + Keep : "");
    }

    public static class AddBillTool
    {
        private const string Help = "add_bill needs a recipe and a bench: add_bill <recipe> at <bench> [keep <count>]";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "add_bill",
            "Add a bill at a bench, such as cook simple meal at a fueled stove or campfire, or make parka at a hand tailor bench, at the nearest bench with that label. "
                + "Without keep, colonists with the matching work make it once. With keep, they make it whenever the colony has fewer than keep of what it makes, and the bill waits while ingredients are missing. For clothes, keep counts the ones colonists wear. "
                + "A bill for the same recipe at the same bench changes its keep. A recipe the bench lacks is refused with the recipes it offers. Your current job goes on.",
            new[]
            {
                new ToolParameter("recipe", "string", "The recipe as the game labels it, such as cook simple meal or make tribalwear"),
                new ToolParameter("bench", "string", "The bench's label, such as fueled stove, campfire or crafting spot"),
                new ToolParameter("keep", "integer", "How many of what it makes to keep in stock; leave it out to make it once", false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("recipe", out string recipe) || !arguments.TryText("bench", out string bench))
                return new WrongArguments("needs a recipe and a bench");
            if (!arguments.Has("keep"))
                return new Made(new AddBill(recipe, bench));
            if (!arguments.TryInt("keep", out int keep) || keep < 1)
                return new WrongArguments("needs keep as a whole number of 1 or more, or no keep to make it once");
            return new Made(new AddBill(recipe, bench, keep));
        }

        private static LineReading ReadLine(string[] words)
        {
            var values = new Dictionary<string, string>();
            if (words.Length >= 2 && words[^2].Equals("keep", StringComparison.OrdinalIgnoreCase))
            {
                values["keep"] = words[^1];
                words = words[..^2];
            }
            int at = Array.FindLastIndex(words, word => word.Equals("at", StringComparison.OrdinalIgnoreCase));
            if (at <= 0 || at == words.Length - 1)
                return new LineNotRead(Help);
            values["recipe"] = string.Join(" ", words[..at]);
            values["bench"] = string.Join(" ", words[(at + 1)..]);
            return new WordsByName(values);
        }
    }
}
