using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace ColonyAgents.Game
{
    public static class Trading
    {
        public static List<TraderFacts> Read(Map map, List<Pawn> colonists)
        {
            if (TradeSession.Active)
                return new List<TraderFacts>();
            return TradersNow(map).Select(trader => Facts(map, colonists, trader)).ToList();
        }

        public static ActionResult Trade(Map map, List<Pawn> colonists, TradeGoods order)
        {
            if (TradeSession.Active)
                return new Refused("a trade window is open in the game, so no other trade can happen until it closes");
            List<ITrader> traders = TradersNow(map);
            List<TraderFacts> facts = traders.Select(trader => Facts(map, colonists, trader)).ToList();
            IReadOnlyList<string> outOfReach = order.Direction == TradeDirection.Sell ? ColonyItemLabels(map) : Array.Empty<string>();
            TradeChoice? choice = TradeRules.Choose(order, facts, outOfReach, out string refusal);
            if (choice == null)
                return new Refused(refusal);
            ITrader chosen = traders[facts.FindIndex(each => ReferenceEquals(each, choice.Trader))];
            List<NegotiatorCandidate> candidates = Candidates(colonists, chosen);
            NegotiatorCandidate? picked = TradeRules.Negotiator(candidates, order.Negotiator, out refusal);
            if (picked == null)
                return new Refused(refusal);
            Pawn negotiator = colonists[candidates.IndexOf(picked)];
            return InSession(chosen, negotiator, deal => Execute(deal, order, choice, picked.Name));
        }

        private static ActionResult Execute(TradeDeal deal, TradeGoods order, TradeChoice choice, string negotiator)
        {
            bool buying = order.Direction == TradeDirection.Buy;
            Tradeable? tradeable = Goods(deal).FirstOrDefault(each => each.Label == choice.Good.Label
                && (buying ? each.CountHeldBy(Transactor.Trader) >= order.Count : each.TraderWillTrade && each.CountHeldBy(Transactor.Colony) >= order.Count));
            if (tradeable == null)
                return new Refused("the game no longer offers " + order.Count + " " + choice.Good.Label + " in this deal");
            Tradeable? silver = deal.CurrencyTradeable;
            if (silver == null)
                return new Refused(choice.Trader.Name + " does not trade for silver");
            int count = buying ? order.Count : -order.Count;
            AcceptanceReport adjust = tradeable.CanAdjustTo(count);
            if (!adjust.Accepted)
                return new Refused("the game does not allow it: " + (adjust.Reason.NullOrEmpty() ? "the count is out of range" : adjust.Reason));
            tradeable.AdjustTo(count);
            deal.UpdateCurrencyCount();
            int colonySilverBefore = silver.CountHeldBy(Transactor.Colony);
            int colonySilverAfter = silver.CountPostDealFor(Transactor.Colony);
            string? notEnough = TradeRules.NotEnoughSilver(order, choice.Trader.Place, colonySilverBefore, colonySilverAfter, silver.CountPostDealFor(Transactor.Trader));
            if (notEnough != null)
                return new Refused(notEnough);
            if (!deal.TryExecute(out bool actuallyTraded) || !actuallyTraded)
                return new Refused("the game did not make the trade");
            return TradeRules.Traded(order, choice.Good.Label, choice.Trader.Name, choice.Trader.Place, negotiator, colonySilverBefore, colonySilverAfter);
        }

        private static List<ITrader> TradersNow(Map map)
        {
            var traders = new List<ITrader>();
            traders.AddRange(map.mapPawns.AllPawnsSpawned
                .Where(pawn => pawn.GetLord()?.LordJob is LordJob_TradeWithColony && pawn.CanTradeNow && pawn.TradeCurrency == TradeCurrency.Silver));
            if (map.listerBuildings.AllBuildingsColonistOfClass<Building_CommsConsole>().Any(console => console.CanUseCommsNow))
                traders.AddRange(map.passingShipManager.passingShips.OfType<TradeShip>()
                    .Where(ship => ship.CanTradeNow && ship.TradeCurrency == TradeCurrency.Silver));
            return traders;
        }

        private static TraderFacts Facts(Map map, List<Pawn> colonists, ITrader trader)
        {
            var facts = new TraderFacts(trader.TraderName, trader.TraderKind.label, trader is Pawn ? TraderPlace.OnMap : TraderPlace.InOrbit)
            {
                Faction = trader is Pawn ? trader.Faction?.Name ?? "" : "",
                HoursLeft = HoursLeft(trader),
                HasPoweredBeacon = Building_OrbitalTradeBeacon.AllPowered(map).Any(),
            };
            List<NegotiatorCandidate> candidates = Candidates(colonists, trader);
            NegotiatorCandidate? best = TradeRules.Negotiator(candidates, "", out string refusal);
            if (best == null)
                return facts with { NoNegotiator = refusal };
            Pawn negotiator = colonists[candidates.IndexOf(best)];
            return InSession(trader, negotiator, deal => facts with
            {
                Negotiator = best.Name,
                NegotiatorSocial = best.Social,
                ColonySilver = deal.CurrencyTradeable?.CountHeldBy(Transactor.Colony) ?? 0,
                TraderSilver = deal.CurrencyTradeable?.CountHeldBy(Transactor.Trader) ?? 0,
                Goods = Goods(deal).Select(Good).ToList(),
                CannotSellReasons = deal.cannotSellReasons.ToList(),
            });
        }

        private static T InSession<T>(ITrader trader, Pawn negotiator, Func<TradeDeal, T> use)
        {
            TradeSession.trader = trader;
            TradeSession.playerNegotiator = negotiator;
            TradeSession.giftMode = false;
            try
            {
                TradeSession.deal = new TradeDeal();
                return use(TradeSession.deal);
            }
            finally
            {
                TradeSession.Close();
            }
        }

        private static IEnumerable<Tradeable> Goods(TradeDeal deal)
        {
            return deal.AllTradeables.Where(each => !each.IsFavor && each.HasAnyThing && !each.IsCurrency && each.AnyThing is not Pawn);
        }

        private static TradeGood Good(Tradeable tradeable)
        {
            int traderHas = tradeable.CountHeldBy(Transactor.Trader);
            int colonyHas = tradeable.CountHeldBy(Transactor.Colony);
            return new TradeGood(tradeable.Label, Kind(tradeable.ThingDef))
            {
                TraderHas = traderHas,
                BuyPrice = traderHas > 0 ? tradeable.GetPriceFor(TradeAction.PlayerBuys) : 0,
                ColonyHas = colonyHas,
                SellPrice = colonyHas > 0 ? tradeable.GetPriceFor(TradeAction.PlayerSells) : 0,
                TraderBuys = tradeable.TraderWillTrade,
            };
        }

        private static TradeKind Kind(ThingDef def)
        {
            if (def.IsMedicine)
                return TradeKind.Medicine;
            if (def == ThingDefOf.ComponentIndustrial || def == ThingDefOf.ComponentSpacer)
                return TradeKind.Components;
            if (def.GetType().Name == "AmmoDef")
                return TradeKind.Ammo;
            if (def.IsWeapon)
                return TradeKind.Weapons;
            if (def.IsApparel)
                return TradeKind.Apparel;
            if (def.IsDrug)
                return TradeKind.Drugs;
            if (def.IsNutritionGivingIngestible)
                return TradeKind.Food;
            if (def.IsStuff || def.CountAsResource)
                return TradeKind.Materials;
            return TradeKind.Other;
        }

        private static List<NegotiatorCandidate> Candidates(List<Pawn> colonists, ITrader trader)
        {
            return colonists.Select(pawn => new NegotiatorCandidate(pawn.Name.ToStringShort, SocialLevel(pawn), CannotNegotiate(pawn, trader))).ToList();
        }

        private static int SocialLevel(Pawn pawn)
        {
            return pawn.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0;
        }

        private static string CannotNegotiate(Pawn pawn, ITrader trader)
        {
            if (pawn.Downed)
                return "is downed";
            if (pawn.InMentalState)
                return "is in a mental break";
            AcceptanceReport report = pawn.CanTradeWith(trader.Faction, trader.TraderKind);
            if (!report.Accepted)
                return report.Reason.NullOrEmpty() ? "may not trade with them" : "cannot trade (" + report.Reason + ")";
            return "";
        }

        private static int? HoursLeft(ITrader trader)
        {
            if (trader is TradeShip ship)
                return Hours(ship.ticksUntilDeparture);
            if (trader is not Pawn pawn || pawn.GetLord() is not Lord lord)
                return null;
            foreach (Transition transition in lord.Graph.transitions)
            {
                if (!transition.sources.Contains(lord.CurLordToil) || transition.target is not LordToil_ExitMapAndEscortCarriers)
                    continue;
                foreach (Trigger trigger in transition.triggers)
                {
                    if (trigger is Trigger_TicksPassed ticks)
                        return Hours(ticks.TicksLeft);
                }
            }
            return null;
        }

        private static int Hours(int ticks)
        {
            return Math.Max(1, (int)Math.Round(ticks / (double)GenDate.TicksPerHour));
        }

        private static IReadOnlyList<string> ColonyItemLabels(Map map)
        {
            return map.listerThings.AllThings
                .Where(thing => thing.def.category == ThingCategory.Item && thing.Spawned && !thing.Position.Fogged(map))
                .Select(thing => thing.GetInnerIfMinified().LabelNoCount)
                .Distinct()
                .ToList();
        }
    }
}
