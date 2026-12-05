using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class TemperatureTextTests
    {
        private static TemperatureFacts Facts(params RoomTemperature[] rooms) => new TemperatureFacts(rooms, ComfortMinCelsius: 16, ComfortMaxCelsius: 26);

        private static string LineFor(string section, string cell) => section.Split('\n').Single(line => line.Contains(cell));

        [Fact]
        public void EachRoomShowsItsRoleCellTemperatureAndRoof()
        {
            string section = TemperatureText.Section(Facts(new RoomTemperature("bedroom", 12, 30, 21.4, 24, FullyRoofed: true)));

            string line = LineFor(section, "(12,30)");
            Assert.Contains("bedroom", line);
            Assert.Contains("21", line);
            Assert.Contains("roofed", line);
        }

        [Fact]
        public void TheComfortableRangeIsGiven()
        {
            string section = TemperatureText.Section(Facts(new RoomTemperature("bedroom", 12, 30, 21, 24, true)));

            Assert.Contains("16", section);
            Assert.Contains("26", section);
        }

        [Fact]
        public void ARoomOutsideTheComfortableRangeIsMarkedTooColdOrTooHot()
        {
            string section = TemperatureText.Section(Facts(
                new RoomTemperature("bedroom", 1, 1, 8, 20, true),
                new RoomTemperature("kitchen", 2, 2, 31, 20, true),
                new RoomTemperature("dining room", 3, 3, 20, 20, true)));

            Assert.Contains("too cold", LineFor(section, "(1,1)"));
            Assert.Contains("too hot", LineFor(section, "(2,2)"));
            Assert.DoesNotContain("too", LineFor(section, "(3,3)"));
        }

        [Fact]
        public void EachRoomSaysWhetherFoodFreezesRotsSlowlyOrRots()
        {
            string section = TemperatureText.Section(Facts(
                new RoomTemperature("storeroom", 1, 1, -4, 20, true),
                new RoomTemperature("storeroom", 2, 2, 6, 20, true),
                new RoomTemperature("storeroom", 3, 3, 15, 20, true)));

            Assert.Contains("frozen", LineFor(section, "(1,1)"));
            Assert.Contains("slowly", LineFor(section, "(2,2)"));
            string warm = LineFor(section, "(3,3)");
            Assert.Contains("rots", warm);
            Assert.DoesNotContain("slowly", warm);
            Assert.DoesNotContain("frozen", warm);
        }

        [Fact]
        public void AnUnfinishedRoofIsShown()
        {
            string line = LineFor(TemperatureText.Section(Facts(new RoomTemperature("", 4, 5, 2, 30, FullyRoofed: false))), "(4,5)");

            Assert.Contains("roof", line);
            Assert.DoesNotContain(" roofed", line);
        }

        [Fact]
        public void HeatersAndCoolersInARoomAreNamed()
        {
            var freezer = new RoomTemperature("storeroom", 7, 8, -5, 16, true) { Climate = new[] { "cooler", "heater without power" } };
            string line = LineFor(TemperatureText.Section(Facts(freezer)), "(7,8)");

            Assert.Contains("cooler", line);
            Assert.Contains("heater without power", line);
        }

        [Fact]
        public void SeveralHeatersOfOneKindAreCounted()
        {
            var bedroom = new RoomTemperature("barracks", 7, 8, 18, 40, true) { Climate = new[] { "heater", "heater", "heater" } };

            Assert.Contains("3", LineFor(TemperatureText.Section(Facts(bedroom)), "(7,8)").Replace("(7,8)", ""));
        }

        [Fact]
        public void ManyRoomsAreCutAndTheRestCounted()
        {
            RoomTemperature[] rooms = Enumerable.Range(0, TemperatureText.MostRoomsShown + 3)
                .Select(index => new RoomTemperature("bedroom", index, 100, 20, 10 + index, true))
                .ToArray();

            string section = TemperatureText.Section(Facts(rooms));

            Assert.Equal(TemperatureText.MostRoomsShown, section.Split('\n').Count(line => line.Contains(",100)")));
            Assert.Contains("3 more", section);
        }

        [Fact]
        public void RoomsWithARoleAreShownBeforeNamelessOnes()
        {
            RoomTemperature[] nameless = Enumerable.Range(0, TemperatureText.MostRoomsShown)
                .Select(index => new RoomTemperature("", index, 100, 20, 50, true))
                .ToArray();
            var freezer = new RoomTemperature("storeroom", 60, 60, -2, 6, true);

            string section = TemperatureText.Section(Facts(nameless.Append(freezer).ToArray()));

            Assert.Contains("(60,60)", section);
        }

        [Fact]
        public void NoEnclosedRoomIsSaid()
        {
            string section = TemperatureText.Section(Facts());

            Assert.Single(section.Split('\n'));
            Assert.Contains("no", section);
        }

        [Fact]
        public void TheOverseerMessageCarriesTheRoomTemperatures()
        {
            var facts = new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 0, 0)
            {
                Temperatures = Facts(new RoomTemperature("bedroom", 12, 30, 5, 24, true)),
            };

            string message = OverseerText.UserMessage(facts, new OverseerMemory(Array.Empty<DecisionNote>()));

            Assert.Contains("too cold", LineFor(message, "(12,30)"));
        }

        [Fact]
        public void TheOverseerIsToldToHeatColdRoomsAndCoolHotOnes()
        {
            Assert.Contains("heater", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("cooler", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("freezer", OverseerText.SystemFor(ToolSets.Overseer));
        }
    }
}
