using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class FuelTextTests
    {
        private static readonly WoodBurner Campfire = new WoodBurner("Campfire", 10);
        private static readonly WoodBurner TorchLamp = new WoodBurner("Torch lamp", 2);

        [Fact]
        public void WithNothingBurningTheLineCountsTheWoodAndSaysNothingBurnsIt()
        {
            string line = FuelText.Line(new FuelSupply(120, new WoodBurner[0]));

            Assert.Contains("120 wood", line);
            Assert.Contains("nothing burns", line);
        }

        [Fact]
        public void TheLineNamesWhatBurnsWoodHowMuchADayAndHowManyDaysTheWoodLasts()
        {
            string line = FuelText.Line(new FuelSupply(120, new[] { Campfire, TorchLamp, Campfire }));

            Assert.Contains("120 wood", line);
            Assert.Contains("Campfire x2", line);
            Assert.Contains("Torch lamp", line);
            Assert.Contains("22 a day", line);
            Assert.Contains("5 days", line);
        }

        [Fact]
        public void WoodThatRunsOutWithinADaySaysSo()
        {
            string line = FuelText.Line(new FuelSupply(5, new[] { Campfire }));

            Assert.Contains("10 a day", line);
            Assert.Contains("less than a day", line);
        }

        [Fact]
        public void TheFuelLineSitsUnderColonyNeeds()
        {
            var facts = new ColonistFacts("Ann", 31, 10, 10, "sowing rice plant", new NeedReading[0])
            {
                ColonyNeeds = new ColonyNeeds(30, 0, 5.4, new FoodEaters(3, 0, 0), 3) { Fuel = new FuelSupply(40, new[] { Campfire }) },
            };

            string[] lines = PerceptionText.Format(facts).Split('\n');
            int needsAt = System.Array.FindIndex(lines, line => line.StartsWith("Colony needs:"));
            string fuel = lines.Skip(needsAt + 1).TakeWhile(line => line.StartsWith("  ")).Single(line => line.TrimStart().StartsWith("Fuel:"));

            Assert.Contains("40 wood", fuel);
            Assert.Contains("4 days", fuel);
        }

        [Fact]
        public void WarmClothesCountsTheColonistsDressedForTheColdestPartOfTheYear()
        {
            var facts = new ColonistFacts("Ann", 31, 10, 10, "sowing rice plant", new NeedReading[0])
            {
                Comfort = new ComfortRange(9, 31),
                OtherColonists = new[]
                {
                    new OtherColonist("Bo", 12, 10, "hauling") { ComfortableDownToCelsius = -25 },
                    new OtherColonist("Cal", 14, 10, "cooking") { ComfortableDownToCelsius = 7 },
                },
                Colony = new ColonyFacts { Seasons = new ChangingSeasons("winter", 4, 4, -20) },
                ColonyNeeds = new ColonyNeeds(30, 0, 5.4, new FoodEaters(3, 0, 0), 3),
            };

            string[] lines = PerceptionText.Format(facts).Split('\n');
            int needsAt = System.Array.FindIndex(lines, line => line.StartsWith("Colony needs:"));
            string warmClothes = lines.Skip(needsAt + 1).TakeWhile(line => line.StartsWith("  ")).Single(line => line.TrimStart().StartsWith("Warm clothes:"));

            Assert.Contains("1 of 3", warmClothes);
            Assert.Contains("-20C", warmClothes);
        }
    }
}
