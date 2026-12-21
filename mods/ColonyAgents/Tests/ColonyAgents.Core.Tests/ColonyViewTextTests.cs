using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ColonyViewTextTests
    {
        private const int AnnX = 120;
        private const int AnnZ = 130;

        private static ColonistFacts Ann(ColonyView? view)
        {
            return new ColonistFacts("Ann", 31, AnnX, AnnZ, "hauling wood", new NeedReading[0])
            {
                ColonyView = view,
                Colony = new ColonyFacts { Date = "5th of Aprimay, 5500", Hour = 14, Season = "spring" },
            };
        }

        private static List<string> Section(ColonyView view)
        {
            List<string> lines = PerceptionText.Format(Ann(view)).Split('\n').Select(line => line.TrimEnd('\r')).ToList();
            int start = lines.IndexOf(ColonyViewText.Heading);
            Assert.True(start >= 0, "the prompt has no colony section");
            int end = lines.FindIndex(start, line => line.StartsWith("Time:"));
            return lines.GetRange(start, end - start);
        }

        private static string Line(IEnumerable<string> section, string containing)
        {
            return section.Single(line => line.Contains(containing));
        }

        private static StockpileZone Stockpile(string label, int minX, int minZ, int maxX, int maxZ, int freeCells = 0)
        {
            return new StockpileZone(label, (maxX - minX + 1) * (maxZ - minZ + 1), new CellBox(minX, minZ, maxX, maxZ), freeCells);
        }

        [Fact]
        public void StockShowsTheLargestKindsFirstWithTheirCounts()
        {
            var view = new ColonyView { Stock = new[] { new StockReading("Wood", 312), new StockReading("Steel", 450), new StockReading("Components", 24) } };

            string stock = Line(Section(view), "Stock:");

            Assert.True(stock.IndexOf("Steel x450") < stock.IndexOf("Wood x312"), stock);
            Assert.True(stock.IndexOf("Wood x312") < stock.IndexOf("Components x24"), stock);
        }

        [Fact]
        public void StockPastItsCapIsCountedAndTheSmallestKindsAreLeftOut()
        {
            StockReading[] kinds = Enumerable.Range(1, ColonyViewText.MostStockKinds + 4).Select(count => new StockReading("Kind" + count, count)).ToArray();

            string stock = Line(Section(new ColonyView { Stock = kinds }), "Stock:");

            Assert.Contains("Kind" + kinds.Length + " x" + kinds.Length, stock);
            Assert.DoesNotContain("Kind1 x1", stock);
            Assert.Contains("4 more", stock);
        }

        [Fact]
        public void ZonesComeNearestFirstWithWhatTheyHoldAndWhereTheyLie()
        {
            var view = new ColonyView
            {
                Zones = new ZoneReading[]
                {
                    Stockpile("Stockpile zone 1", 140, 130, 147, 135, freeCells: 30),
                    new GrowingZone("Growing zone 1", 36, new CellBox(100, 125, 105, 130), "Rice plant", 20),
                },
            };

            List<string> section = Section(view);
            string growing = Line(section, "Growing zone 1");
            string stockpile = Line(section, "Stockpile zone 1");

            Assert.True(section.IndexOf(growing) < section.IndexOf(stockpile));
            Assert.Contains("Rice plant", growing);
            Assert.Contains("36 cells", growing);
            Assert.Contains("20 sown", growing);
            Assert.Contains("(100,125)", growing);
            Assert.Contains("(105,130)", growing);
            Assert.Contains("15 cells away", growing);
            Assert.Contains("48 cells", stockpile);
            Assert.Contains("30 free", stockpile);
            Assert.Contains("20 cells away", stockpile);
        }

        [Theory]
        [InlineData(120, 130, 0)]
        [InlineData(95, 130, 15)]
        [InlineData(126, 140, 10)]
        [InlineData(115, 132, 0)]
        public void AZoneIsAsFarAsItsNearestEdge(int cellX, int cellZ, int cellsAway)
        {
            var bounds = new CellBox(110, 125, 120, 132);

            Assert.Equal(cellsAway, bounds.CellsAwayFrom(cellX, cellZ));
        }

        [Fact]
        public void OnlyTheNearestZonesUpToTheCapAreShownAndTheRestCounted()
        {
            ZoneReading[] zones = Enumerable.Range(1, ColonyViewText.MostZones + 7)
                .Select(step => (ZoneReading)Stockpile("Zone " + step, AnnX + step * 10, AnnZ, AnnX + step * 10 + 2, AnnZ + 2))
                .ToArray();

            List<string> section = Section(new ColonyView { Zones = zones });

            for (int step = 1; step <= ColonyViewText.MostZones; step++)
                Assert.Single(section, line => line.Contains("Zone " + step + ":"));
            Assert.DoesNotContain(section, line => line.Contains("Zone " + (ColonyViewText.MostZones + 1) + ":"));
            Assert.Contains(section, line => line.Contains("7 more"));
        }

        [Fact]
        public void BuildingsOfOneKindShowTheirCountAndTheNearestOne()
        {
            var view = new ColonyView
            {
                Buildings = new[]
                {
                    new PlacedThing("Wall", 110, 140),
                    new PlacedThing("Wall", 117, 133),
                    new PlacedThing("Wall", 100, 100),
                    new PlacedThing("Fueled stove", 125, 130),
                },
            };

            List<string> section = Section(view);
            string walls = Line(section, "Wall");
            string stove = Line(section, "Fueled stove");

            Assert.Contains("x3", walls);
            Assert.Contains("(117,133)", walls);
            Assert.Contains("4 cells away", walls);
            Assert.Contains("(125,130)", stove);
            Assert.True(section.IndexOf(walls) < section.IndexOf(stove));
        }

        [Fact]
        public void BlueprintsAndFramesOfOneThingAreCountedApart()
        {
            var view = new ColonyView
            {
                Planned = Enumerable.Range(0, 4).Select(step => new PlannedBuild("Wall", 100, 120 + step, BuildStage.Blueprint))
                    .Append(new PlannedBuild("Wall", 100, 124, BuildStage.Frame))
                    .ToArray(),
            };

            List<string> section = Section(view);

            Assert.Contains("x4", Line(section, "Wall blueprint"));
            Assert.DoesNotContain(" x", Line(section, "Wall frame"));
        }

        [Fact]
        public void BillsNameTheirBenchAndHowFarTheyHaveCome()
        {
            var view = new ColonyView
            {
                Bills = new[]
                {
                    new BillReading("Cook simple meal", "Fueled stove", 125, 130, new RepeatCount(5)),
                    new BillReading("Make tribalwear", "Crafting spot", 118, 130, new RepeatUntilHave(4, 1)),
                    new BillReading("Butcher creature", "Butcher spot", 130, 130, new RepeatForever()) { Suspended = true },
                },
            };

            List<string> section = Section(view);
            string meals = Line(section, "Cook simple meal");
            string tribalwear = Line(section, "Make tribalwear");

            Assert.Contains("Fueled stove", meals);
            Assert.Contains("(125,130)", meals);
            Assert.Contains("5", meals.Substring(meals.IndexOf("(125,130)") + "(125,130)".Length));
            Assert.Contains("1 of 4", tribalwear);
            Assert.Contains("suspended", Line(section, "Butcher creature"));
            Assert.True(section.IndexOf(tribalwear) < section.IndexOf(meals));
        }

        [Fact]
        public void AnEmptyColonySaysSoForEachGroup()
        {
            List<string> section = Section(new ColonyView());

            Assert.Equal(7, section.Count);
            Assert.All(section.Skip(1), line => Assert.Contains("none", line));
        }

        [Fact]
        public void FertileSoilNamesThePatchHowMuchOfItCanBeFarmedAndHowFarItIs()
        {
            string soil = Line(Section(new ColonyView { FertileSoil = new SoilPatch(100, 120, 107, 127, 60, 13) }), "Fertile soil:");

            Assert.Contains("(100,120)", soil);
            Assert.Contains("(107,127)", soil);
            Assert.Contains("60 of 64", soil);
            Assert.Contains("13 cells away", soil);
            Assert.Contains(SoilFinder.MostCellsAway.ToString(), Line(Section(new ColonyView()), "Fertile soil:"));
        }

        [Fact]
        public void AColonistOffTheMapGetsNoColonySection()
        {
            Assert.DoesNotContain(ColonyViewText.Heading, PerceptionText.Format(Ann(null)));
        }

        [Fact]
        public void TheSectionStaysSmallWhateverTheColonyHolds()
        {
            string longLabel = new string('W', 100);
            const int far = 999;
            const int many = 99999;
            IEnumerable<int> fifty = Enumerable.Range(0, 50);
            var view = new ColonyView
            {
                Stock = fifty.Select(step => new StockReading(longLabel + step, many - step)).ToArray(),
                Zones = fifty.Select(step => (ZoneReading)new GrowingZone(longLabel + step, many, new CellBox(far, far, far, far), longLabel, many)).ToArray(),
                Buildings = fifty.Select(step => new PlacedThing(step + longLabel, far, far)).ToArray(),
                Planned = fifty.Select(step => new PlannedBuild(step + longLabel, far, far, BuildStage.Frame)).ToArray(),
                Bills = fifty.Select(step => new BillReading(longLabel, longLabel, far, far, new RepeatUntilHave(many, many)) { Suspended = true }).ToArray(),
                FertileSoil = new SoilPatch(far, far, far, far, many, many),
            };

            const int mostCharacters = 2000;
            int characters = string.Join("\n", Section(view)).Length;

            Assert.True(characters <= mostCharacters, characters + " characters");
        }
    }
}
