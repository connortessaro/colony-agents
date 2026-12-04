using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PowerTextTests
    {
        private static readonly PowerNetReading MainNet = new PowerNetReading(120, 95, Generators: 1, ProducedWatts: 1000, NeededWatts: 650, Batteries: 2, StoredWattDays: 320, CapacityWattDays: 2000, Users: 5);

        [Fact]
        public void ANetShowsItsCellPowerMadeAndNeededAndStoredEnergy()
        {
            string section = PowerText.Section(new[] { MainNet }, Array.Empty<UnpoweredBuilding>());

            Assert.Contains("(120,95)", section);
            Assert.Contains("1000", section);
            Assert.Contains("650", section);
            Assert.Contains("320", section);
            Assert.Contains("2000", section);
        }

        [Fact]
        public void AColonyWithNoGeneratorIsToldSoPlainly()
        {
            string none = PowerText.Section(Array.Empty<PowerNetReading>(), Array.Empty<UnpoweredBuilding>());
            string onlyConduit = PowerText.Section(new[] { MainNet with { Generators = 0, ProducedWatts = 0 } }, Array.Empty<UnpoweredBuilding>());
            string withGenerator = PowerText.Section(new[] { MainNet }, Array.Empty<UnpoweredBuilding>());

            Assert.Contains("no generator", none);
            Assert.Contains("no generator", onlyConduit);
            Assert.DoesNotContain("no generator", withGenerator);
        }

        [Fact]
        public void BuildingsOnNoNetAreListedWithTheirCells()
        {
            string section = PowerText.Section(new[] { MainNet }, new[] { new UnpoweredBuilding("electric heater", 118, 92), new UnpoweredBuilding("standing lamp", 121, 99) });

            Assert.Contains("electric heater", section);
            Assert.Contains("(118,92)", section);
            Assert.Contains("standing lamp", section);
            Assert.Contains("(121,99)", section);
        }

        [Fact]
        public void TheBiggestNetsAreShownAndTheRestCounted()
        {
            var nets = Enumerable.Range(1, PowerText.MostNetsShown + 2)
                .Select(index => MainNet with { X = index, Z = index, ProducedWatts = index * 100 })
                .ToList();

            string section = PowerText.Section(nets, Array.Empty<UnpoweredBuilding>());

            int biggest = PowerText.MostNetsShown + 2;
            Assert.Contains("(" + biggest + "," + biggest + ")", section);
            Assert.DoesNotContain("(1,1)", section);
            Assert.Contains("2 more", section);
        }

        [Fact]
        public void ManyUnpoweredBuildingsAreCountedPastTheShownOnes()
        {
            var unpowered = Enumerable.Range(1, PowerText.MostUnpoweredShown + 3).Select(index => new UnpoweredBuilding("lamp", index, 0)).ToList();

            string section = PowerText.Section(new[] { MainNet }, unpowered);

            Assert.DoesNotContain("(" + (PowerText.MostUnpoweredShown + 1) + ",0)", section);
            Assert.Contains("3 more", section);
        }

        [Fact]
        public void TheOverseerMessageCarriesThePowerSection()
        {
            var facts = new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 0, 0)
            {
                PowerNets = new[] { MainNet },
                Unpowered = new[] { new UnpoweredBuilding("electric heater", 118, 92) },
            };

            string message = OverseerText.UserMessage(facts, new OverseerMemory("", Array.Empty<DecisionNote>()));

            Assert.Contains("(120,95)", message);
            Assert.Contains("(118,92)", message);
        }
    }
}
