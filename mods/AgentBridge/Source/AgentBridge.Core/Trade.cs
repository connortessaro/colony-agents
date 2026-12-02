using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public sealed class NegotiatorSeen
    {
        public string Name = "";
        public bool Spawned;
        public bool Downed;
        public bool InMentalState;
        public bool CanTalk;
        public bool SocialDisabled;
    }

    public sealed class TradeRowSeen
    {
        public string Label = "";
        public string? DefName;
        public double PriceToBuy;
        public double PriceToSell;
        public int TraderCount;
        public int ColonyCount;
    }

    public sealed class TradeDone
    {
        public string Trader = "";
        public string TraderId = "";
        public string Item = "";
        public int Quantity;
        public int Cost;
        public int ColonySilverBefore;
        public int ColonySilverAfter;
        public int ColonyCountBefore;
        public int ColonyCountAfter;
        public string Message = "";
    }

    public static class TradeRules
    {
        public const string AnyTrader = "any";

        public static Refusal? CheckQuantity(double quantity)
        {
            if (Math.Floor(quantity) != quantity)
            {
                return new Refusal(RefusalCode.WrongType, "`quantity` is " + quantity + ", not a whole number.", "Send a whole number: positive buys, negative sells.");
            }
            if (quantity == 0)
            {
                return new Refusal(RefusalCode.OutOfRange, "`quantity` is 0, so there is nothing to trade.", "Send a positive number to buy, a negative number to sell.");
            }
            return null;
        }

        public static Refusal? WhyCannotNegotiate(NegotiatorSeen negotiator)
        {
            string name = negotiator.Name;
            string? why = null;
            if (!negotiator.Spawned)
            {
                why = name + " is not on a map.";
            }
            else if (negotiator.Downed)
            {
                why = name + " is downed and cannot negotiate.";
            }
            else if (negotiator.InMentalState)
            {
                why = name + " is in a mental break and cannot negotiate.";
            }
            else if (!negotiator.CanTalk)
            {
                why = name + " cannot talk.";
            }
            else if (negotiator.SocialDisabled)
            {
                why = name + " is incapable of social work and cannot trade.";
            }
            return why == null ? null : new Refusal(RefusalCode.NotNow, why, "Pick another colonist to negotiate.");
        }

        public static bool WantsAnyTrader(string? wanted) => wanted == null || PawnNames.SameText(wanted, AnyTrader);

        public static Refusal NoTrader(string? wanted, IReadOnlyList<string> tradersOnMap)
        {
            if (tradersOnMap.Count == 0)
            {
                return new Refusal(RefusalCode.NotNow, "No trader on the map will trade now.", "Wait for a trade caravan or a visitor with goods.");
            }
            return new Refusal(RefusalCode.NotFound, "No trader has the id or name " + wanted + ".", "Traders on the map: " + string.Join(", ", tradersOnMap) + ".");
        }

        public static bool ItemMatches(string wanted, string? defName, string? defLabel, string label)
        {
            return PawnNames.SameText(defName, wanted) || PawnNames.SameText(defLabel, wanted) || PawnNames.SameText(label, wanted);
        }

        public static Refusal ItemNotOffered(string trader, string item, bool buying)
        {
            return buying
                ? new Refusal(RefusalCode.NotFound, trader + " does not stock " + item + ".", "Call trader_stock to see what " + trader + " sells.")
                : new Refusal(RefusalCode.NotFound, "The colony has no " + item + " that " + trader + " will buy. Items must be in the home area or a stockpile.", "Call trader_stock to see what the colony can sell.");
        }

        public static Refusal NotEnoughSilver(int quantity, string item, int cost, int colonySilver)
        {
            return new Refusal(
                RefusalCode.NotNow,
                "Not enough silver: " + quantity + " " + item + " cost " + cost + ", the colony has " + colonySilver + " where the trader can see it.",
                "Buy fewer, or sell something first.");
        }

        public static Json StockReply(string trader, string traderId, int colonySilver, int traderSilver, IEnumerable<TradeRowSeen> rows)
        {
            return Json.Object(
                ("trader", trader),
                ("traderId", traderId),
                ("colonySilver", colonySilver),
                ("traderSilver", traderSilver),
                ("rows", Json.List(rows.Select(row => Json.Object(
                    ("label", row.Label),
                    ("defName", row.DefName),
                    ("priceToBuy", Facts.Round(row.PriceToBuy, 2)),
                    ("priceToSell", Facts.Round(row.PriceToSell, 2)),
                    ("traderCount", row.TraderCount),
                    ("colonyCount", row.ColonyCount))))));
        }

        public static Json TradeReply(TradeDone done)
        {
            return Json.Object(
                ("changed", true),
                ("trader", done.Trader),
                ("traderId", done.TraderId),
                ("item", done.Item),
                ("quantity", done.Quantity),
                ("cost", done.Cost),
                ("message", done.Message),
                ("before", Json.Object(("colonySilver", done.ColonySilverBefore), ("colonyCount", done.ColonyCountBefore))),
                ("after", Json.Object(("colonySilver", done.ColonySilverAfter), ("colonyCount", done.ColonyCountAfter))));
        }
    }
}
