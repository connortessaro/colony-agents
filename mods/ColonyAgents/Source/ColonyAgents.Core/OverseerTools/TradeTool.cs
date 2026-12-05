using System;
using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public enum TradeDirection
    {
        Buy,
        Sell,
    }

    public sealed record TradeGoods(TradeDirection Direction, int Count, string Item, string Negotiator = "") : ColonistAction
    {
        public override string Line => "trade " + TradeTool.DealWord(Direction) + " " + Count + " " + Item + (Negotiator.Length > 0 ? " by " + Negotiator : "");
        public override bool StartsJob => false;
    }

    public static class TradeTool
    {
        private const string Help = "trade needs buy or sell, a count and an item: trade buy|sell <count> <item> [by <negotiator>]";
        private const string Need = "needs deal as buy or sell, a count of at least 1, and item, the label as listed under " + TraderText.Header;

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "trade",
            "Buy from or sell to a trader listed under " + TraderText.Header + ", a caravan on the map or a ship in orbit, at the prices listed there. The deal is done at once: the colony pays in silver the trader can take, and the colonist with the best Social skill negotiates unless I name one.",
            new[]
            {
                new ToolParameter("deal", "string", "buy or sell"),
                new ToolParameter("count", "integer", "How many to buy or sell"),
                new ToolParameter("item", "string", "The item's label, as listed under " + TraderText.Header),
                new ToolParameter("negotiator", "string", "The colonist who negotiates; leave out for the best one", Required: false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = ReadLine,
        };

        public static string DealWord(TradeDirection direction)
        {
            return direction == TradeDirection.Buy ? "buy" : "sell";
        }

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("deal", out string deal) || !arguments.TryInt("count", out int count) || count < 1 || !arguments.TryText("item", out string item))
                return new WrongArguments(Need);
            TradeDirection direction;
            if (deal.Trim().Equals("buy", StringComparison.OrdinalIgnoreCase))
                direction = TradeDirection.Buy;
            else if (deal.Trim().Equals("sell", StringComparison.OrdinalIgnoreCase))
                direction = TradeDirection.Sell;
            else
                return new WrongArguments(Need);
            arguments.TryText("negotiator", out string negotiator);
            return new Made(new TradeGoods(direction, count, item, negotiator));
        }

        private static LineReading ReadLine(string[] words)
        {
            if (words.Length < 3)
                return new LineNotRead(Help);
            var values = new Dictionary<string, string> { ["deal"] = words[0], ["count"] = words[1] };
            string[] itemWords = words[2..];
            int by = Array.FindLastIndex(itemWords, word => word.Equals("by", StringComparison.OrdinalIgnoreCase));
            if (by > 0 && by < itemWords.Length - 1)
            {
                values["negotiator"] = string.Join(" ", itemWords[(by + 1)..]);
                itemWords = itemWords[..by];
            }
            values["item"] = string.Join(" ", itemWords);
            return new WordsByName(values);
        }
    }
}
