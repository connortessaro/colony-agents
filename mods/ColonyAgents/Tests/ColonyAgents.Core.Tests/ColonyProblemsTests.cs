using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ColonyProblemsTests
    {
        private static string[] Lines(ColonyFacts colony)
        {
            return ColonyText.Format(colony, 50, 50).Replace("\r", "").TrimEnd('\n').Split('\n');
        }

        private static string[] Block(ColonyFacts colony, string header)
        {
            string[] lines = Lines(colony);
            int headerIndex = Array.IndexOf(lines, header);
            Assert.True(headerIndex >= 0, "no line is: " + header);
            return lines.Skip(headerIndex + 1).TakeWhile(line => line.StartsWith("  ")).ToArray();
        }

        [Fact]
        public void AColonyWithNoProblemHasNoProblemsBlock()
        {
            Assert.DoesNotContain("Problems:", Lines(new ColonyFacts()));
        }

        [Fact]
        public void AMissingGrowingZoneIsAProblem()
        {
            Assert.Equal(new[] { "  no growing zone yet" }, Block(new ColonyFacts { NoGrowingZone = true }, "Problems:"));
        }

        [Fact]
        public void AStockpileZoneSaysHowManyCellsAreFree()
        {
            var colony = new ColonyFacts { Zones = new[] { new ZoneReading("Stockpile zone 1", 18, 124, 111) { FreeCells = 0 } } };

            string zoneLine = Block(colony, "Zones:").Single();

            Assert.Contains("18 cells", zoneLine);
            Assert.Contains("0 free", zoneLine);
        }

        [Fact]
        public void MoreStacksOutsideStorageThanFreeStockpileCellsIsAProblemNamingTheCounts()
        {
            var colony = new ColonyFacts
            {
                Zones = new[] { new ZoneReading("Stockpile zone 1", 18, 124, 111) { FreeCells = 1 } },
                StacksOutsideStorage = 7,
                MealsOutsideStorage = 35,
            };

            string problem = Block(colony, "Problems:").Single();

            Assert.Contains("7", problem);
            Assert.Contains("35 meals", problem);
            Assert.Contains("1 free", problem);
        }

        [Fact]
        public void StacksOutsideStorageWithRoomInTheStockpilesAreNoProblem()
        {
            var colony = new ColonyFacts
            {
                Zones = new[] { new ZoneReading("Stockpile zone 1", 40, 124, 111) { FreeCells = 20 } },
                StacksOutsideStorage = 7,
                MealsOutsideStorage = 35,
            };

            Assert.DoesNotContain("Problems:", Lines(colony));
        }

        [Fact]
        public void ProblemsComeAfterBillsAndBeforeAlerts()
        {
            string[] lines = Lines(new ColonyFacts { NoGrowingZone = true });
            int bills = Array.IndexOf(lines, "Bills:");
            int problems = Array.IndexOf(lines, "Problems:");
            int alerts = Array.IndexOf(lines, "Alerts:");
            Assert.True(bills >= 0 && bills < problems && problems < alerts);
        }
    }
}
