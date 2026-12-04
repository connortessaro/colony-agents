using System;
using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record QueueBill(string Recipe, string Bench, int Keep = 0) : ColonistAction
    {
        public override string Line => "bill " + Recipe + " at " + Bench + (Keep > 0 ? " keep " + Keep : "");
        public override bool StartsJob => false;
    }

    public sealed record StopBill(string Recipe, string Bench) : ColonistAction
    {
        public override string Line => "bill " + Recipe + " at " + Bench + " keep 0";
        public override bool StartsJob => false;
    }

    public static class BillTool
    {
        private const string Help = "bill needs a recipe and a bench: bill <recipe> at <bench> [keep <count>]";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "bill",
            "Set a standing bill at a bench, as listed under Recipes at benches. Colonists with the matching work make the recipe whenever the colony has fewer than keep of what it makes, and it waits while ingredients are missing. A recipe whose product the game cannot count, such as butchering, runs forever. A bill for the same recipe at the same bench changes its keep, and keep 0 stops and removes it.",
            new[]
            {
                new ToolParameter("recipe", "string", "The recipe"),
                new ToolParameter("bench", "string", "The bench label"),
                new ToolParameter("keep", "integer", "How many of the product to keep in stock; 0 stops the bill"),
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
            bool keepGiven = arguments.Has("keep");
            int keep = 0;
            if (keepGiven && (!arguments.TryInt("keep", out keep) || keep < 0))
                return new WrongArguments("needs a recipe, a bench, and keep as a whole number: 0 stops the bill");
            return new Made(keepGiven && keep == 0 ? new StopBill(recipe, bench) : new QueueBill(recipe, bench, keep));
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
