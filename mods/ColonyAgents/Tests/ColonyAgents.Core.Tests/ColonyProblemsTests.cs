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
        public void WorkNobodyHasOnIsAProblem()
        {
            var colony = new ColonyFacts { WorkNobodyHasOn = new[] { "Growing", "PlantCutting" } };
            Assert.Equal(new[] { "  nobody has these work types on: Growing, PlantCutting" }, Block(colony, "Problems:"));
        }

        [Fact]
        public void BothProblemsShowOnTheirOwnLines()
        {
            var colony = new ColonyFacts { NoGrowingZone = true, WorkNobodyHasOn = new[] { "Growing" } };
            Assert.Equal(new[] { "  no growing zone yet", "  nobody has these work types on: Growing" }, Block(colony, "Problems:"));
        }

        [Fact]
        public void ProblemsComeAfterWorkPrioritiesAndBeforeAlerts()
        {
            string[] lines = Lines(new ColonyFacts { NoGrowingZone = true });
            int work = Array.IndexOf(lines, "Your work priorities (1 is done first):");
            int problems = Array.IndexOf(lines, "Problems:");
            int alerts = Array.IndexOf(lines, "Alerts:");
            Assert.True(work < problems && problems < alerts);
        }

        [Fact]
        public void StockThatIsAllForbiddenSaysSo()
        {
            var colony = new ColonyFacts { Stock = new[] { new StockReading("Cougar corpse", 3) { Forbidden = 3 } } };
            Assert.Equal(new[] { "  Cougar corpse x3, all forbidden" }, Block(colony, "Stock on the map:"));
        }

        [Fact]
        public void StockThatIsPartlyForbiddenCountsThem()
        {
            var colony = new ColonyFacts { Stock = new[] { new StockReading("Wood", 45) { Forbidden = 10 } } };
            Assert.Equal(new[] { "  Wood x45, 10 forbidden" }, Block(colony, "Stock on the map:"));
        }

        [Fact]
        public void StockThatIsNotForbiddenHasNoMark()
        {
            var colony = new ColonyFacts { Stock = new[] { new StockReading("Wood", 45) } };
            Assert.Equal(new[] { "  Wood x45" }, Block(colony, "Stock on the map:"));
        }
    }
}
