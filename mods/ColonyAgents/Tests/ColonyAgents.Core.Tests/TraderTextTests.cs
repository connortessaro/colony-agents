using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class TraderTextTests
    {
        private static readonly OverseenColonist Anna = new OverseenColonist("Anna", 27, "hauling steel", 64, 51, 100);

        private static TraderFacts Caravan(params TradeGood[] goods) =>
            new TraderFacts("Ana", "bulk goods trader", TraderPlace.OnMap)
            {
                Faction = "Free Union",
                HoursLeft = 9,
                ColonySilver = 340,
                TraderSilver = 1200,
                Negotiator = "Bob",
                NegotiatorSocial = 8,
                Goods = goods,
            };

        private static string Line(string section, string startingWith) =>
            section.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.StartsWith(startingWith)) ?? "";

        [Fact]
        public void WithNoTraderThereIsNoSection()
        {
            Assert.Equal("", TraderText.Section(Array.Empty<TraderFacts>()));
            string message = OverseerText.UserMessage(new OverseerFacts(new[] { Anna }, new ColonyFacts(), 0, 0), new OverseerMemory(Array.Empty<DecisionNote>()));
            Assert.DoesNotContain(TraderText.Header, message);
        }

        [Fact]
        public void TheMessageShowsATraderWhenOneCanTrade()
        {
            var facts = new OverseerFacts(new[] { Anna }, new ColonyFacts(), 0, 0) { Traders = new[] { Caravan() } };

            string message = OverseerText.UserMessage(facts, new OverseerMemory(Array.Empty<DecisionNote>()));

            Assert.Contains(TraderText.Header, message);
            Assert.Contains("bulk goods trader", message);
        }

        [Fact]
        public void TheSectionSaysWhoTradesHowLongItStaysTheSilverAndTheNegotiator()
        {
            string section = TraderText.Section(new[] { Caravan() });

            Assert.Contains("Ana", section);
            Assert.Contains("Free Union", section);
            Assert.Contains("9 hours", section);
            Assert.Contains("340", section);
            Assert.Contains("1200", section);
            Assert.Contains("Bob", section);
            Assert.Contains("Social 8", section);
        }

        [Fact]
        public void GoodsForSaleShowTheCountAndThePriceForTheNegotiator()
        {
            string section = TraderText.Section(new[] { Caravan(new TradeGood("herbal medicine", TradeKind.Medicine) { TraderHas = 12, BuyPrice = 14.2 }, new TradeGood("wood", TradeKind.Materials) { TraderHas = 500, BuyPrice = 1.43 }) });

            Assert.Contains("herbal medicine x12 at 14", section);
            Assert.Contains("wood x500 at 1.4", section);
        }

        [Fact]
        public void GoodsForSaleAreGroupedByKindWithMedicineBeforeMaterials()
        {
            string section = TraderText.Section(new[] { Caravan(new TradeGood("steel", TradeKind.Materials) { TraderHas = 300, BuyPrice = 2.6 }, new TradeGood("herbal medicine", TradeKind.Medicine) { TraderHas = 12, BuyPrice = 14.2 }) });

            Assert.True(section.IndexOf("herbal medicine", StringComparison.Ordinal) < section.IndexOf("steel", StringComparison.Ordinal));
            Assert.Contains("herbal medicine", Line(section, "Medicine"));
            Assert.Contains("steel", Line(section, "Materials"));
        }

        [Fact]
        public void EachKindShowsAFewItemsAndCountsTheRest()
        {
            TradeGood[] materials = Enumerable.Range(1, 10).Select(number => new TradeGood("stone " + number, TradeKind.Materials) { TraderHas = 10 * number, BuyPrice = 1 }).ToArray();

            string line = Line(TraderText.Section(new[] { Caravan(materials) }), "Materials");

            Assert.Equal(TraderText.MostPerKind, Enumerable.Range(1, 10).Count(number => line.Contains("stone " + number + " x")));
            Assert.Contains("stone 10 x", line);
            Assert.Contains((10 - TraderText.MostPerKind).ToString(), line);
        }

        [Fact]
        public void WhatTheColonyCanSellShowsTheMostValuableFirstAndOnlyWhatTheTraderBuys()
        {
            TradeGood wood = new TradeGood("wood", TradeKind.Materials) { ColonyHas = 900, SellPrice = 0.8 };
            TradeGood silverware = new TradeGood("jade", TradeKind.Materials) { ColonyHas = 40, SellPrice = 4, TraderBuys = false };
            TradeGood rice = new TradeGood("rice", TradeKind.Food) { ColonyHas = 30, SellPrice = 0.7 };

            string section = TraderText.Section(new[] { Caravan(rice, silverware, wood) });

            Assert.Contains("wood x900 at 0.8", section);
            Assert.Contains("rice x30 at 0.7", section);
            Assert.DoesNotContain("jade", section);
        }

        [Fact]
        public void WhatTheColonyCanSellIsCapped()
        {
            TradeGood[] stock = Enumerable.Range(1, 12).Select(number => new TradeGood("good " + number, TradeKind.Other) { ColonyHas = number, SellPrice = 10 }).ToArray();

            string section = TraderText.Section(new[] { Caravan(stock) });

            Assert.Equal(TraderText.MostColonySells, Enumerable.Range(1, 12).Count(number => section.Contains("good " + number + " x")));
            Assert.Contains("good 12 x12", section);
            Assert.DoesNotContain("good 1 x1 ", section);
        }

        [Fact]
        public void AShipWithoutAPoweredBeaconSaysTheColonyNeedsOne()
        {
            var ship = new TraderFacts("Star Hauler", "exotic goods trader", TraderPlace.InOrbit) { Negotiator = "Bob", NegotiatorSocial = 8 };

            Assert.Contains("orbital trade beacon", TraderText.Section(new[] { ship }));
        }

        [Fact]
        public void ATraderNobodyCanTalkToShowsWhy()
        {
            var ship = new TraderFacts("Imperial ship", "imperial trader", TraderPlace.InOrbit) { HasPoweredBeacon = true, NoNegotiator = "nobody holds the royal title it needs" };

            string section = TraderText.Section(new[] { ship });

            Assert.Contains("royal title", section);
        }

        [Fact]
        public void CausesTheGameGivesForUnsellableItemsAreShown()
        {
            TraderFacts caravan = Caravan() with { CannotSellReasons = new[] { "items near an ancient danger cannot be sold" } };

            Assert.Contains("ancient danger", TraderText.Section(new[] { caravan }));
        }
    }
}
