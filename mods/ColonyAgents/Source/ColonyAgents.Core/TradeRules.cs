using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record NegotiatorCandidate(string Name, int Social, string CannotTrade = "");

    public sealed record TradeChoice(TraderFacts Trader, TradeGood Good);

    public static class TradeRules
    {
        public const string NoTrader = "no trader can trade now: a trader caravan must be on the map, or a trade ship in orbit while the colony has a powered comms console";
        public const int MostLabelsInRefusal = 8;

        public static NegotiatorCandidate? Negotiator(IReadOnlyList<NegotiatorCandidate> candidates, string asked, out string refusal)
        {
            refusal = "";
            if (asked.Length > 0)
            {
                NegotiatorCandidate? named = candidates.FirstOrDefault(candidate => NameMatching.Same(asked, candidate.Name));
                if (named == null)
                {
                    refusal = "there is no colonist named " + asked + ". Colonists: " + string.Join(", ", candidates.Select(candidate => candidate.Name));
                    return null;
                }
                if (named.CannotTrade.Length > 0)
                {
                    refusal = named.Name + " cannot negotiate: " + named.Name + " " + named.CannotTrade;
                    return null;
                }
                return named;
            }
            NegotiatorCandidate? best = candidates.Where(candidate => candidate.CannotTrade.Length == 0).OrderByDescending(candidate => candidate.Social).FirstOrDefault();
            if (best == null)
                refusal = candidates.Count == 0
                    ? "no colonist is on the map to negotiate"
                    : "no colonist can negotiate: " + string.Join("; ", candidates.Select(candidate => candidate.Name + " " + candidate.CannotTrade));
            return best;
        }

        public static TradeChoice? Choose(TradeGoods order, IReadOnlyList<TraderFacts> traders, IReadOnlyList<string> colonyItemsOutOfReach, out string refusal)
        {
            refusal = "";
            if (traders.Count == 0)
            {
                refusal = NoTrader;
                return null;
            }
            List<TraderFacts> open = traders.Where(trader => trader.Negotiator.Length > 0).ToList();
            if (open.Count == 0)
            {
                refusal = string.Join("; ", traders.Select(trader => "no colonist can trade with " + trader.Name + ": " + trader.NoNegotiator));
                return null;
            }
            string asked = NameMatching.WithoutCellAndStackCount(order.Item);
            return order.Direction == TradeDirection.Buy
                ? ChooseToBuy(order, asked, open, out refusal)
                : ChooseToSell(order, asked, open, colonyItemsOutOfReach, out refusal);
        }

        public static string? NotEnoughSilver(TradeGoods order, TraderPlace place, int colonySilverBefore, int colonySilverAfter, int traderSilverAfter)
        {
            if (order.Direction == TradeDirection.Buy && colonySilverAfter < 0)
                return "not enough silver: " + order.Count + " " + order.Item + " cost " + (colonySilverBefore - colonySilverAfter) + " silver and the colony has " + colonySilverBefore + " silver the trader can take"
                    + (place == TraderPlace.InOrbit ? "; a ship takes only silver within range of a powered orbital trade beacon" : "")
                    + ". Sell something first or buy fewer";
            if (order.Direction == TradeDirection.Sell && traderSilverAfter < 0)
            {
                int worth = colonySilverAfter - colonySilverBefore;
                return "the trader has only " + (traderSilverAfter + worth) + " silver and " + order.Count + " " + order.Item + " are worth " + worth + " silver. Sell fewer";
            }
            return null;
        }

        public static Done Traded(TradeGoods order, string label, string trader, TraderPlace place, string negotiator, int colonySilverBefore, int colonySilverAfter)
        {
            string delivery = place == TraderPlace.InOrbit ? " What the colony gets comes down by drop pod." : " What the colony gets lies by the trader's caravan for haulers to take to a stockpile.";
            if (order.Direction == TradeDirection.Buy)
                return new Done("bought " + order.Count + " " + label + " from " + trader + " for " + (colonySilverBefore - colonySilverAfter) + " silver with " + negotiator + " negotiating; the colony has " + colonySilverAfter + " silver left." + delivery);
            return new Done("sold " + order.Count + " " + label + " to " + trader + " for " + (colonySilverAfter - colonySilverBefore) + " silver with " + negotiator + " negotiating; the colony now has " + colonySilverAfter + " silver." + delivery);
        }

        private static TradeChoice? ChooseToBuy(TradeGoods order, string asked, IReadOnlyList<TraderFacts> traders, out string refusal)
        {
            refusal = "";
            List<TradeChoice> offers = traders.SelectMany(trader => trader.Goods.Where(good => good.TraderHas > 0).Select(good => new TradeChoice(trader, good))).ToList();
            List<string> forSale = offers.Select(offer => offer.Good.Label).Distinct().ToList();
            IReadOnlyList<string> labels = NameMatching.Matching(asked, forSale);
            if (labels.Count == 0)
            {
                refusal = "no trader sells " + order.Item + ". For sale: " + (forSale.Count == 0 ? "nothing" : string.Join(", ", NameMatching.Closest(asked, forSale, MostLabelsInRefusal)));
                return null;
            }
            if (labels.Count > 1)
            {
                refusal = Several(order.Item, labels);
                return null;
            }
            List<TradeChoice> matching = offers.Where(offer => offer.Good.Label == labels[0]).ToList();
            TradeChoice? cheapest = matching.Where(offer => offer.Good.TraderHas >= order.Count).OrderBy(offer => offer.Good.BuyPrice).FirstOrDefault();
            if (cheapest == null)
            {
                TradeChoice most = matching.OrderByDescending(offer => offer.Good.TraderHas).First();
                refusal = most.Trader.Name + " has only " + most.Good.TraderHas + " " + labels[0] + " for sale";
            }
            return cheapest;
        }

        private static TradeChoice? ChooseToSell(TradeGoods order, string asked, IReadOnlyList<TraderFacts> traders, IReadOnlyList<string> colonyItemsOutOfReach, out string refusal)
        {
            refusal = "";
            List<TradeChoice> held = traders.SelectMany(trader => trader.Goods.Where(good => good.ColonyHas > 0).Select(good => new TradeChoice(trader, good))).ToList();
            IReadOnlyList<string> labels = NameMatching.Matching(asked, held.Select(offer => offer.Good.Label).Distinct().ToList());
            if (labels.Count == 0)
            {
                refusal = NameMatching.Matching(asked, colonyItemsOutOfReach).Count > 0
                    ? OutOfReach(order.Item, traders)
                    : "the colony has no " + order.Item + " a trader can take. It can sell: " + CanSell(asked, held);
                List<string> causes = traders.SelectMany(trader => trader.CannotSellReasons).Distinct().ToList();
                if (causes.Count > 0)
                    refusal += ". The game also says: " + string.Join("; ", causes);
                return null;
            }
            if (labels.Count > 1)
            {
                refusal = Several(order.Item, labels);
                return null;
            }
            List<TradeChoice> matching = held.Where(offer => offer.Good.Label == labels[0]).ToList();
            List<TradeChoice> buying = matching.Where(offer => offer.Good.TraderBuys).ToList();
            if (buying.Count == 0)
            {
                refusal = string.Join(" and ", matching.Select(offer => offer.Trader.Name).Distinct()) + " does not buy " + labels[0];
                return null;
            }
            TradeChoice? best = buying.Where(offer => offer.Good.ColonyHas >= order.Count).OrderByDescending(offer => offer.Good.SellPrice).FirstOrDefault();
            if (best == null)
                refusal = "the colony has only " + buying.Max(offer => offer.Good.ColonyHas) + " " + labels[0] + " where the trader can take it";
            return best;
        }

        private static string OutOfReach(string item, IReadOnlyList<TraderFacts> traders)
        {
            var causes = new List<string>();
            if (traders.Any(trader => trader.Place == TraderPlace.OnMap))
                causes.Add("a caravan takes only items in the home area or a stockpile that it can reach");
            if (traders.Any(trader => trader.Place == TraderPlace.InOrbit))
                causes.Add("a ship takes only items within range of a powered orbital trade beacon");
            return "the colony's " + item + " is not where a trader can take it: " + string.Join("; ", causes);
        }

        private static string CanSell(string asked, IReadOnlyList<TradeChoice> held)
        {
            List<string> sellable = held.Where(offer => offer.Good.TraderBuys).Select(offer => offer.Good.Label).Distinct().ToList();
            return sellable.Count == 0 ? "nothing" : string.Join(", ", NameMatching.Closest(asked, sellable, MostLabelsInRefusal));
        }

        private static string Several(string item, IReadOnlyList<string> labels)
        {
            return item + " fits several items; name one: " + string.Join(", ", labels.Take(MostLabelsInRefusal));
        }
    }
}
