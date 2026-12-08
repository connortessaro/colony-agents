using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class RoomQualityTests
    {
        private static string LineFor(RoomTemperature room) =>
            TemperatureText.Section(new TemperatureFacts(new[] { room }, 16, 26)).Split('\n').Single(line => line.Contains("(" + room.CellX + "," + room.CellZ + ")"));

        [Fact]
        public void ABedroomShowsTheGameStagesOfItsImpressivenessBeautyCleanlinessAndSpaceAndItsOwner()
        {
            var bedroom = new RoomTemperature("bedroom", 12, 30, 21, 24, true)
            {
                Quality = new RoomQuality("dull", "ugly", "dirty", "cramped") { Owners = new[] { "Ana" } },
            };

            string line = LineFor(bedroom);

            Assert.Contains("dull", line);
            Assert.Contains("ugly", line);
            Assert.Contains("dirty", line);
            Assert.Contains("cramped", line);
            Assert.Contains("Ana", line);
        }

        [Fact]
        public void ABarracksNamesEveryOwner()
        {
            var barracks = new RoomTemperature("barracks", 5, 6, 21, 40, true)
            {
                Quality = new RoomQuality("awful", "neutral", "clean", "average-sized") { Owners = new[] { "Ana", "Bo", "Cy" } },
            };

            string line = LineFor(barracks);

            Assert.Contains("Ana", line);
            Assert.Contains("Bo", line);
            Assert.Contains("Cy", line);
        }

        [Fact]
        public void TheOverseerMessageCarriesTheRoomQuality()
        {
            var facts = new OverseerFacts(System.Array.Empty<OverseenColonist>(), new ColonyFacts(), 0, 0)
            {
                Temperatures = new TemperatureFacts(new[]
                {
                    new RoomTemperature("dining room", 9, 9, 21, 30, true) { Quality = new RoomQuality("mediocre", "pretty", "very dirty", "spacious") },
                }, 16, 26),
            };

            string message = OverseerText.UserMessage(facts, new OverseerMemory(System.Array.Empty<DecisionNote>()));

            Assert.Contains("very dirty", message.Split('\n').Single(line => line.Contains("(9,9)")));
        }
    }
}
