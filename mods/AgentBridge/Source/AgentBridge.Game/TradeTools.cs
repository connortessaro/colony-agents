using System;
using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace AgentBridge.Game
{
    public static class TradeTools
    {
        public static ToolResult TraderStock(Json arguments)
        {
            Pawn? trader = OpenTradeSession(arguments, out Refusal? refusal);
            if (trader == null)
            {
                return ToolResult.Refused(refusal!);
            }
            try
            {
                TradeDeal deal = TradeSession.deal;
                List<TradeRowSeen> rows = deal.AllTradeables
                    .Where(tradeable => !tradeable.IsCurrency && tradeable.TraderWillTrade)
                    .Select(tradeable => new TradeRowSeen
                    {
                        Label = tradeable.LabelCap,
                        DefName = tradeable.ThingDef?.defName,
                        PriceToBuy = tradeable.GetPriceFor(TradeAction.PlayerBuys),
                        PriceToSell = tradeable.GetPriceFor(TradeAction.PlayerSells),
                        TraderCount = tradeable.CountHeldBy(Transactor.Trader),
                        ColonyCount = tradeable.CountHeldBy(Transactor.Colony),
                    })
                    .ToList();
                return ToolResult.Done(TradeRules.StockReply(
                    trader.LabelShort,
                    Readers.PawnId(trader),
                    deal.CurrencyTradeable?.CountHeldBy(Transactor.Colony) ?? 0,
                    deal.CurrencyTradeable?.CountHeldBy(Transactor.Trader) ?? 0,
                    rows));
            }
            finally
            {
                TradeSession.Close();
            }
        }

        public static ToolResult Trade(Json arguments)
        {
            double quantityNumber = arguments.Get("quantity")!.AsNumber;
            Refusal? badQuantity = TradeRules.CheckQuantity(quantityNumber);
            if (badQuantity != null)
            {
                return ToolResult.Refused(badQuantity);
            }
            Pawn? trader = OpenTradeSession(arguments, out Refusal? refusal);
            if (trader == null)
            {
                return ToolResult.Refused(refusal!);
            }
            try
            {
                return ExecuteTrade(trader, arguments.TextOrNull("item")!, (int)quantityNumber);
            }
            finally
            {
                TradeSession.Close();
            }
        }

        private static ToolResult ExecuteTrade(Pawn trader, string item, int quantity)
        {
            TradeDeal deal = TradeSession.deal;
            bool buying = quantity > 0;
            int wantedCount = Math.Abs(quantity);
            Transactor side = buying ? Transactor.Trader : Transactor.Colony;
            List<Tradeable> matches = MatchingTradeables(deal, item);
            Tradeable? chosen = matches.FirstOrDefault(tradeable => tradeable.CountHeldBy(side) >= wantedCount)
                ?? matches.FirstOrDefault(tradeable => tradeable.CountHeldBy(side) > 0);
            if (chosen == null)
            {
                return ToolResult.Refused(TradeRules.ItemNotOffered(trader.LabelShort, item, buying));
            }
            string itemLabel = chosen.Label;
            ThingDef? itemDef = chosen.ThingDef;
            int silverBefore = deal.CurrencyTradeable?.CountHeldBy(Transactor.Colony) ?? 0;
            int countBefore = chosen.CountHeldBy(Transactor.Colony);

            AcceptanceReport adjustment = chosen.CanAdjustTo(quantity);
            if (!adjustment.Accepted)
            {
                return ToolResult.Refused(new Refusal(
                    RefusalCode.RefusedByGame,
                    "Cannot trade " + wantedCount + " " + itemLabel + ": " + adjustment.Reason + " (trader has " + chosen.CountHeldBy(Transactor.Trader) + ", colony has " + countBefore + ").",
                    "Trade a smaller quantity."));
            }
            chosen.AdjustTo(quantity);
            deal.UpdateCurrencyCount();
            Tradeable? currency = deal.CurrencyTradeable;
            if (currency == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NotNow, "This trade has no silver row, so it cannot be paid.", "Trade with another trader."));
            }
            int cost = Math.Abs(currency.CountToTransfer);
            if (currency.CountPostDealFor(Transactor.Colony) < 0)
            {
                return ToolResult.Refused(TradeRules.NotEnoughSilver(wantedCount, itemLabel, cost, silverBefore));
            }
            if (!deal.DoesTraderHaveEnoughSilver())
            {
                return ToolResult.Refused(new Refusal(
                    RefusalCode.NotNow,
                    trader.LabelShort + " has only " + currency.CountHeldBy(Transactor.Trader) + " silver and cannot pay " + cost + ".",
                    "Sell fewer."));
            }
            if (!deal.TryExecute(out bool actuallyTraded) || !actuallyTraded)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.RefusedByGame, "The game refused the trade of " + wantedCount + " " + itemLabel + ".", "Check the game log."));
            }

            TradeDeal dealAfter = TradeSession.deal;
            Tradeable? sameItemAfter = dealAfter.AllTradeables.FirstOrDefault(tradeable => !tradeable.IsCurrency && tradeable.ThingDef == itemDef);
            string message = (buying ? "Bought " : "Sold ") + wantedCount + " " + itemLabel + " for " + cost + " silver with " + trader.LabelShort + ".";
            if (buying)
            {
                message += " The goods drop where the caravan carried them, near the trader or its pack animal.";
            }
            return ToolResult.Done(TradeRules.TradeReply(new TradeDone
            {
                Trader = trader.LabelShort,
                TraderId = Readers.PawnId(trader),
                Item = itemLabel,
                Quantity = quantity,
                Cost = cost,
                ColonySilverBefore = silverBefore,
                ColonySilverAfter = dealAfter.CurrencyTradeable?.CountHeldBy(Transactor.Colony) ?? 0,
                ColonyCountBefore = countBefore,
                ColonyCountAfter = sameItemAfter?.CountHeldBy(Transactor.Colony) ?? 0,
                Message = message,
            }));
        }

        private static List<Tradeable> MatchingTradeables(TradeDeal deal, string item)
        {
            return deal.AllTradeables
                .Where(tradeable => !tradeable.IsCurrency && tradeable.TraderWillTrade
                    && TradeRules.ItemMatches(item, tradeable.ThingDef?.defName, tradeable.ThingDef?.label, tradeable.Label))
                .ToList();
        }

        private static Pawn? OpenTradeSession(Json arguments, out Refusal? refusal)
        {
            refusal = null;
            if (Current.Game == null || Find.CurrentMap == null)
            {
                refusal = new Refusal(RefusalCode.NoGame, "No game is loaded.", "Load a save first.");
                return null;
            }
            if (TradeSession.Active)
            {
                refusal = new Refusal(RefusalCode.NotNow, "A trade window is already open.", "Close the trade window first.");
                return null;
            }
            string negotiatorName = arguments.TextOrNull("negotiator")!;
            Pawn? negotiator = PawnLookup.Colonist(negotiatorName);
            if (negotiator == null)
            {
                refusal = PawnLookup.NoColonist(negotiatorName);
                return null;
            }
            refusal = TradeRules.WhyCannotNegotiate(new NegotiatorSeen
            {
                Name = negotiator.LabelShort,
                Spawned = negotiator.Spawned,
                Downed = negotiator.Downed,
                InMentalState = negotiator.InMentalState,
                CanTalk = negotiator.health.capacities.CapableOf(PawnCapacityDefOf.Talking),
                SocialDisabled = negotiator.skills == null || negotiator.skills.GetSkill(SkillDefOf.Social).TotallyDisabled,
            });
            if (refusal != null)
            {
                return null;
            }
            string? wantedTrader = arguments.TextOrNull("trader");
            List<Pawn> traders = negotiator.Map.mapPawns.AllPawnsSpawned.Where(pawn => pawn.CanTradeNow).ToList();
            Pawn? trader = TradeRules.WantsAnyTrader(wantedTrader)
                ? traders.FirstOrDefault()
                : traders.FirstOrDefault(pawn => PawnLookup.Matches(pawn, wantedTrader!));
            if (trader == null)
            {
                refusal = TradeRules.NoTrader(wantedTrader, traders.Select(pawn => pawn.LabelShort + " (" + Readers.PawnId(pawn) + ", " + pawn.TraderKind.label + ")").ToList());
                return null;
            }
            refusal = WhyCannotTradeWith(negotiator, trader);
            if (refusal != null)
            {
                return null;
            }
            TradeSession.SetupWith(trader, negotiator, giftMode: false);
            return trader;
        }

        private static Refusal? WhyCannotTradeWith(Pawn negotiator, Pawn trader)
        {
            if (!negotiator.CanReach(trader, PathEndMode.OnCell, Danger.Deadly))
            {
                return new Refusal(RefusalCode.NotNow, negotiator.LabelShort + " has no path to " + trader.LabelShort + ".", "Pick a colonist who can reach the trader.");
            }
            if (trader.mindState.traderDismissed)
            {
                return new Refusal(RefusalCode.NotNow, trader.LabelShort + " was dismissed and no longer trades.", "Wait for another trader.");
            }
            AcceptanceReport allowed = negotiator.CanTradeWith(trader.Faction, trader.TraderKind);
            if (!allowed.Accepted)
            {
                return new Refusal(RefusalCode.RefusedByGame, negotiator.LabelShort + " cannot trade with " + trader.LabelShort + ": " + (allowed.Reason.NullOrEmpty() ? "missing royal title" : allowed.Reason) + ".", "Pick another negotiator.");
            }
            return null;
        }
    }
}
