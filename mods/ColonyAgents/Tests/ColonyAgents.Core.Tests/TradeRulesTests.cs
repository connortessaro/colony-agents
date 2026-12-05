using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class TradeRulesTests
    {
        private static readonly TradeGood HerbalMedicine = new TradeGood("herbal medicine", TradeKind.Medicine) { TraderHas = 12, BuyPrice = 14.2 };
        private static readonly TradeGood Steel = new TradeGood("steel", TradeKind.Materials) { TraderHas = 300, BuyPrice = 2.6 };
        private static readonly TradeGood Wood = new TradeGood("wood", TradeKind.Materials) { ColonyHas = 900, SellPrice = 0.8 };
        private static readonly TradeGood Jade = new TradeGood("jade", TradeKind.Materials) { ColonyHas = 40, SellPrice = 4, TraderBuys = false };

        private static TraderFacts Caravan(params TradeGood[] goods) =>
            new TraderFacts("Ana", "bulk goods trader", TraderPlace.OnMap) { Goods = goods, ColonySilver = 340, TraderSilver = 1200, Negotiator = "Bob", NegotiatorSocial = 8 };

        private static TraderFacts Ship(params TradeGood[] goods) =>
            new TraderFacts("Star Hauler", "exotic goods trader", TraderPlace.InOrbit) { Goods = goods, ColonySilver = 100, TraderSilver = 2000, Negotiator = "Bob", NegotiatorSocial = 8, HasPoweredBeacon = true };

        private static TradeChoice? Choose(TradeGoods order, out string refusal, params TraderFacts[] traders) =>
            TradeRules.Choose(order, traders, Array.Empty<string>(), out refusal);

        [Fact]
        public void TheBestSocialColonistWhoCanTradeNegotiates()
        {
            var candidates = new[]
            {
                new NegotiatorCandidate("Anna", 3),
                new NegotiatorCandidate("Bob", 12, "is downed"),
                new NegotiatorCandidate("Cleo", 8),
            };

            NegotiatorCandidate? picked = TradeRules.Negotiator(candidates, "", out _);

            Assert.Equal("Cleo", picked?.Name);
        }

        [Fact]
        public void ANamedNegotiatorIsUsedEvenWhenAnotherIsBetter()
        {
            var candidates = new[] { new NegotiatorCandidate("Anna", 3), new NegotiatorCandidate("Cleo", 8) };

            Assert.Equal("Anna", TradeRules.Negotiator(candidates, "anna", out _)?.Name);
        }

        [Fact]
        public void ANamedNegotiatorWhoCannotTradeIsRefusedWithTheCause()
        {
            var candidates = new[] { new NegotiatorCandidate("Bob", 12, "is downed"), new NegotiatorCandidate("Cleo", 8) };

            Assert.Null(TradeRules.Negotiator(candidates, "Bob", out string refusal));
            Assert.Contains("Bob", refusal);
            Assert.Contains("downed", refusal);
        }

        [Fact]
        public void WhenNobodyCanTradeTheRefusalGivesEachCause()
        {
            var candidates = new[] { new NegotiatorCandidate("Bob", 12, "is downed"), new NegotiatorCandidate("Cleo", 0, "is incapable of Social") };

            Assert.Null(TradeRules.Negotiator(candidates, "", out string refusal));
            Assert.Contains("downed", refusal);
            Assert.Contains("incapable of Social", refusal);
        }

        [Fact]
        public void AnUnknownNegotiatorIsRefusedWithTheColonistsNames()
        {
            var candidates = new[] { new NegotiatorCandidate("Anna", 3), new NegotiatorCandidate("Cleo", 8) };

            Assert.Null(TradeRules.Negotiator(candidates, "Zed", out string refusal));
            Assert.Contains("Zed", refusal);
            Assert.Contains("Anna", refusal);
            Assert.Contains("Cleo", refusal);
        }

        [Fact]
        public void WithNoTraderTheRefusalSaysHowTradersCome()
        {
            Assert.Null(Choose(new TradeGoods(TradeDirection.Buy, 5, "steel"), out string refusal));

            Assert.Contains("caravan", refusal);
            Assert.Contains("comms console", refusal);
        }

        [Fact]
        public void BuyingFindsTheItemByItsListedLabel()
        {
            TradeChoice? choice = Choose(new TradeGoods(TradeDirection.Buy, 5, "herbal medicine x12"), out _, Caravan(HerbalMedicine, Steel));

            Assert.Equal(HerbalMedicine, choice?.Good);
            Assert.Equal("Ana", choice?.Trader.Name);
        }

        [Fact]
        public void AnItemNoTraderSellsIsRefusedWithWhatIsForSale()
        {
            Assert.Null(Choose(new TradeGoods(TradeDirection.Buy, 1, "assault rifle"), out string refusal, Caravan(HerbalMedicine, Steel, Wood)));

            Assert.Contains("assault rifle", refusal);
            Assert.Contains("herbal medicine", refusal);
            Assert.Contains("steel", refusal);
            Assert.DoesNotContain("wood", refusal);
        }

        [Fact]
        public void BuyingMoreThanTheTraderHasIsRefusedWithItsStock()
        {
            Assert.Null(Choose(new TradeGoods(TradeDirection.Buy, 20, "herbal medicine"), out string refusal, Caravan(HerbalMedicine)));

            Assert.Contains("12", refusal);
        }

        [Fact]
        public void WhenTwoTradersSellTheItemTheCheaperOneIsChosen()
        {
            TradeGood dearSteel = Steel with { BuyPrice = 3.1 };

            TradeChoice? choice = Choose(new TradeGoods(TradeDirection.Buy, 50, "steel"), out _, Caravan(dearSteel), Ship(Steel));

            Assert.Equal("Star Hauler", choice?.Trader.Name);
        }

        [Fact]
        public void ALabelThatFitsSeveralItemsIsRefusedWithEachOne()
        {
            var parka = new TradeGood("cloth parka (normal)", TradeKind.Apparel) { TraderHas = 1, BuyPrice = 120 };
            var woolParka = new TradeGood("alpaca wool parka (good)", TradeKind.Apparel) { TraderHas = 1, BuyPrice = 300 };

            Assert.Null(Choose(new TradeGoods(TradeDirection.Buy, 1, "parka"), out string refusal, Caravan(parka, woolParka)));

            Assert.Contains("cloth parka (normal)", refusal);
            Assert.Contains("alpaca wool parka (good)", refusal);
        }

        [Fact]
        public void SellingFindsTheColonysItem()
        {
            TradeChoice? choice = Choose(new TradeGoods(TradeDirection.Sell, 200, "wood"), out _, Caravan(Steel, Wood));

            Assert.Equal(Wood, choice?.Good);
        }

        [Fact]
        public void SellingWhatTheTraderDoesNotBuyIsRefused()
        {
            Assert.Null(Choose(new TradeGoods(TradeDirection.Sell, 10, "jade"), out string refusal, Caravan(Jade)));

            Assert.Contains("jade", refusal);
            Assert.Contains("Ana", refusal);
        }

        [Fact]
        public void SellingMoreThanTheColonyHasInReachIsRefusedWithTheCount()
        {
            Assert.Null(Choose(new TradeGoods(TradeDirection.Sell, 1000, "wood"), out string refusal, Caravan(Wood)));

            Assert.Contains("900", refusal);
        }

        [Fact]
        public void SellingToAShipWhatLiesAwayFromTheBeaconIsRefusedNamingTheBeacon()
        {
            TradeChoice? choice = TradeRules.Choose(new TradeGoods(TradeDirection.Sell, 10, "steel"), new[] { Ship(Wood) }, new[] { "steel" }, out string refusal);

            Assert.Null(choice);
            Assert.Contains("steel", refusal);
            Assert.Contains("orbital trade beacon", refusal);
        }

        [Fact]
        public void SellingToACaravanWhatLiesOutsideTheHomeAreaIsRefusedNamingWhereItMustBe()
        {
            TradeChoice? choice = TradeRules.Choose(new TradeGoods(TradeDirection.Sell, 10, "steel"), new[] { Caravan(Wood) }, new[] { "steel" }, out string refusal);

            Assert.Null(choice);
            Assert.Contains("home area", refusal);
            Assert.Contains("stockpile", refusal);
        }

        [Fact]
        public void SellingWhatTheColonyDoesNotHaveIsRefusedWithWhatItCanSell()
        {
            Assert.Null(Choose(new TradeGoods(TradeDirection.Sell, 10, "gold"), out string refusal, Caravan(Wood, Steel)));

            Assert.Contains("gold", refusal);
            Assert.Contains("wood", refusal);
        }

        [Fact]
        public void BuyingWithTooLittleSilverIsRefusedWithTheCostAndTheSilver()
        {
            string? refusal = TradeRules.NotEnoughSilver(new TradeGoods(TradeDirection.Buy, 5, "herbal medicine"), TraderPlace.OnMap, colonySilverBefore: 40, colonySilverAfter: -31, traderSilverAfter: 1271);

            Assert.NotNull(refusal);
            Assert.Contains("71", refusal);
            Assert.Contains("40", refusal);
        }

        [Fact]
        public void BuyingFromAShipWithTooLittleSilverSaysSilverMustBeNearTheBeacon()
        {
            string? refusal = TradeRules.NotEnoughSilver(new TradeGoods(TradeDirection.Buy, 5, "steel"), TraderPlace.InOrbit, colonySilverBefore: 0, colonySilverAfter: -13, traderSilverAfter: 2013);

            Assert.Contains("orbital trade beacon", refusal);
        }

        [Fact]
        public void SellingToATraderWithTooLittleSilverIsRefusedWithItsSilver()
        {
            string? refusal = TradeRules.NotEnoughSilver(new TradeGoods(TradeDirection.Sell, 900, "wood"), TraderPlace.OnMap, colonySilverBefore: 340, colonySilverAfter: 1060, traderSilverAfter: -120);

            Assert.NotNull(refusal);
            Assert.Contains("600", refusal);
            Assert.Contains("720", refusal);
        }

        [Fact]
        public void AnAffordableDealPasses()
        {
            Assert.Null(TradeRules.NotEnoughSilver(new TradeGoods(TradeDirection.Buy, 5, "herbal medicine"), TraderPlace.OnMap, colonySilverBefore: 340, colonySilverAfter: 269, traderSilverAfter: 1271));
        }

        [Fact]
        public void ADoneTradeReportsWhatChangedHandsAndTheSilverLeft()
        {
            Done done = TradeRules.Traded(new TradeGoods(TradeDirection.Buy, 5, "herbal medicine"), "herbal medicine", "Ana", TraderPlace.OnMap, "Bob", colonySilverBefore: 340, colonySilverAfter: 269);

            Assert.Contains("5 herbal medicine", done.Description);
            Assert.Contains("Ana", done.Description);
            Assert.Contains("Bob", done.Description);
            Assert.Contains("71", done.Description);
            Assert.Contains("269", done.Description);
        }

        [Fact]
        public void ADoneSaleReportsTheSilverGained()
        {
            Done done = TradeRules.Traded(new TradeGoods(TradeDirection.Sell, 200, "wood"), "wood", "Star Hauler", TraderPlace.InOrbit, "Bob", colonySilverBefore: 100, colonySilverAfter: 260);

            Assert.Contains("200 wood", done.Description);
            Assert.Contains("160", done.Description);
            Assert.Contains("260", done.Description);
            Assert.Contains("drop pod", done.Description);
        }
    }
}
