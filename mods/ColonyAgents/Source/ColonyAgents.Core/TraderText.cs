using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public enum TradeKind
    {
        Medicine,
        Food,
        Components,
        Weapons,
        Ammo,
        Apparel,
        Materials,
        Drugs,
        Other,
    }

    public enum TraderPlace
    {
        OnMap,
        InOrbit,
    }

    public sealed record TradeGood(string Label, TradeKind Kind)
    {
        public int TraderHas { get; init; }
        public double BuyPrice { get; init; }
        public int ColonyHas { get; init; }
        public double SellPrice { get; init; }
        public bool TraderBuys { get; init; } = true;
    }

    public sealed record TraderFacts(string Name, string Kind, TraderPlace Place)
    {
        public string Faction { get; init; } = "";
        public int? HoursLeft { get; init; }
        public bool HasPoweredBeacon { get; init; }
        public int ColonySilver { get; init; }
        public int TraderSilver { get; init; }
        public string Negotiator { get; init; } = "";
        public int NegotiatorSocial { get; init; }
        public string NoNegotiator { get; init; } = "";
        public IReadOnlyList<TradeGood> Goods { get; init; } = Array.Empty<TradeGood>();
        public IReadOnlyList<string> CannotSellReasons { get; init; } = Array.Empty<string>();
    }

    public static class TraderText
    {
        public const string Header = "Traders";
        public const int MostPerKind = 4;
        public const int MostColonySells = 8;

        public static string Section(IReadOnlyList<TraderFacts> traders)
        {
            if (traders.Count == 0)
                return "";
            var text = new StringBuilder(Header + " (buy and sell with trade; prices are silver for one item when the named negotiator deals):");
            foreach (TraderFacts trader in traders)
                AppendTrader(text, trader);
            return text.ToString();
        }

        public static string Price(double price)
        {
            return price < 10
                ? Math.Round(price, 1).ToString("0.#", CultureInfo.InvariantCulture)
                : Math.Round(price).ToString("0", CultureInfo.InvariantCulture);
        }

        public static string KindName(TradeKind kind)
        {
            return kind switch
            {
                TradeKind.Apparel => "Armor and clothing",
                _ => kind.ToString(),
            };
        }

        private static void AppendTrader(StringBuilder text, TraderFacts trader)
        {
            text.Append("\n  ").Append(trader.Name).Append(", ").Append(trader.Kind);
            if (trader.Faction.Length > 0)
                text.Append(" of ").Append(trader.Faction);
            text.Append(trader.Place == TraderPlace.OnMap ? ", a caravan on the map" : ", a ship in orbit reached through the comms console");
            if (trader.HoursLeft is int hours)
                text.Append(", leaves in about ").Append(hours).Append(hours == 1 ? " hour" : " hours");
            text.Append('.');
            if (trader.Place == TraderPlace.InOrbit && !trader.HasPoweredBeacon)
                text.Append(" The colony has no powered orbital trade beacon, so it can neither sell to the ship nor pay it: only goods and silver within a beacon's range count.");
            else
                text.Append(" The colony has ").Append(trader.ColonySilver).Append(" silver the trader can take")
                    .Append(trader.Place == TraderPlace.InOrbit ? " (within orbital trade beacon range)" : "")
                    .Append("; the trader has ").Append(trader.TraderSilver).Append(" silver.");
            if (trader.Negotiator.Length == 0)
            {
                text.Append(" No colonist can trade with it: ").Append(trader.NoNegotiator).Append('.');
                return;
            }
            text.Append(' ').Append(trader.Negotiator).Append(" (Social ").Append(trader.NegotiatorSocial).Append(") negotiates best.");
            AppendForSale(text, trader.Goods);
            AppendColonyCanSell(text, trader.Goods);
            if (trader.CannotSellReasons.Count > 0)
                text.Append("\n    Some colony items cannot be sold: ").Append(string.Join("; ", trader.CannotSellReasons)).Append('.');
        }

        private static void AppendForSale(StringBuilder text, IReadOnlyList<TradeGood> goods)
        {
            List<IGrouping<TradeKind, TradeGood>> kinds = goods.Where(good => good.TraderHas > 0)
                .GroupBy(good => good.Kind)
                .OrderBy(kind => kind.Key)
                .ToList();
            text.Append("\n    For sale:");
            if (kinds.Count == 0)
                text.Append(" nothing");
            foreach (IGrouping<TradeKind, TradeGood> kind in kinds)
            {
                List<TradeGood> shown = kind.OrderByDescending(good => good.TraderHas * good.BuyPrice).ToList();
                text.Append("\n      ").Append(KindName(kind.Key)).Append(": ")
                    .Append(string.Join(", ", shown.Take(MostPerKind).Select(good => Item(good.Label, good.TraderHas, good.BuyPrice))));
                if (shown.Count > MostPerKind)
                    text.Append(", and ").Append(shown.Count - MostPerKind).Append(" more");
            }
        }

        private static void AppendColonyCanSell(StringBuilder text, IReadOnlyList<TradeGood> goods)
        {
            List<TradeGood> sellable = goods.Where(good => good.ColonyHas > 0 && good.TraderBuys)
                .OrderByDescending(good => good.ColonyHas * good.SellPrice)
                .ToList();
            text.Append("\n    It buys from the colony, most value first: ");
            if (sellable.Count == 0)
                text.Append("nothing the colony has where the trader can take it");
            text.Append(string.Join(", ", sellable.Take(MostColonySells).Select(good => Item(good.Label, good.ColonyHas, good.SellPrice))));
            if (sellable.Count > MostColonySells)
                text.Append(", and ").Append(sellable.Count - MostColonySells).Append(" more");
        }

        private static string Item(string label, int count, double price)
        {
            return label + " x" + count + " at " + Price(price);
        }
    }
}
