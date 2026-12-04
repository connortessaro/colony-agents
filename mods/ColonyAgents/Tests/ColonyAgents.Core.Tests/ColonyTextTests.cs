using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;
using Xunit.Abstractions;

namespace ColonyAgents.Core.Tests
{
    public class ColonyTextTests
    {
        private const int ColonistX = 59;
        private const int ColonistZ = 95;

        private readonly ITestOutputHelper output;

        public ColonyTextTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        private static string Format(ColonyFacts colony)
        {
            return ColonyText.Format(colony, ColonistX, ColonistZ).Replace("\r", "");
        }

        private static string[] Block(ColonyFacts colony, string header)
        {
            string[] lines = Format(colony).TrimEnd('\n').Split('\n');
            int headerIndex = Array.IndexOf(lines, header);
            Assert.True(headerIndex >= 0, "no line is: " + header);
            return lines.Skip(headerIndex + 1).TakeWhile(line => line.StartsWith("  ")).ToArray();
        }

        private static MapThing[] ThingsInARow(string label, int howMany)
        {
            return Enumerable.Range(1, howMany).Select(step => new MapThing(label, ColonistX + step, ColonistZ)).ToArray();
        }

        private static MapThing[] KindsInARow(int howMany)
        {
            return Enumerable.Range(1, howMany).Select(step => new MapThing("Kind " + step, ColonistX + step, ColonistZ)).ToArray();
        }

        private static ColonyFacts SampleColony()
        {
            return new ColonyFacts
            {
                Date = "5th of Aprimay, 5500",
                Hour = 14,
                Season = "spring",
                DaysSinceLanding = 2,
                Weather = "Clear",
                OutdoorCelsius = 21,
                Stock = new[]
                {
                    new StockReading("Granite chunk", 3),
                    new StockReading("Wood", 45),
                    new StockReading("Muffalo corpse", 1),
                    new StockReading("Berries", 12),
                },
                Trees = new[]
                {
                    new MapThing("Oak tree", 59, 140),
                    new MapThing("Oak tree", 62, 99),
                    new MapThing("Poplar tree", 50, 95),
                },
                WildPlants = new[]
                {
                    new MapThing("Agave", 100, 95),
                    new MapThing("Raspberry bush", 70, 80),
                },
                WildAnimals = new[]
                {
                    new AnimalReading("Warg", 100, 40, true, false, true),
                    new AnimalReading("Muffalo", 75, 95, false, true, false),
                    new AnimalReading("Hare", 60, 96, false, false, false),
                },
                Buildings = new[]
                {
                    new MapThing("Wall", 63, 98),
                    new MapThing("Wall", 63, 95),
                    new MapThing("Wall", 63, 97),
                    new MapThing("Wall", 63, 96),
                    new MapThing("Campfire", 60, 95),
                    new MapThing("Sleeping spot", 58, 92),
                },
                Blueprints = new[] { new MapThing("Door (blueprint)", 63, 99) },
                Designations = new[]
                {
                    new MapThing("CutPlant", 62, 99),
                    new MapThing("Hunt", 75, 95),
                    new MapThing("CutPlant", 50, 95),
                },
                Zones = new[]
                {
                    new ZoneReading("Growing zone 1", 36, 40, 100),
                    new ZoneReading("Stockpile zone 1", 24, 56, 90),
                },
                Benches = new[]
                {
                    new BenchReading("Crafting spot", 70, 95, new[] { "make tribalwear", "make short bow" }),
                    new BenchReading("Campfire", 60, 95, new[] { "cook simple meal", "burn apparel" }),
                    new BenchReading("Campfire", 61, 95, new[] { "cook simple meal", "burn apparel" }),
                    new BenchReading("Butcher spot", 58, 90, new string[0]),
                },
                Bills = new[]
                {
                    new BillReading("Make tribalwear", "Crafting spot", "1 left, started"),
                    new BillReading("Make club", "Crafting spot", "forever, suspended"),
                    new BillReading("Butcher creature", "Butcher spot", ""),
                },
                WorkPriorities = new[]
                {
                    new WorkPriorityReading("Firefighter", 1, false),
                    new WorkPriorityReading("Doctor", 3, false),
                    new WorkPriorityReading("Cooking", 1, false),
                    new WorkPriorityReading("Hunting", 0, false),
                    new WorkPriorityReading("Art", 0, true),
                    new WorkPriorityReading("Hauling", 4, false),
                },
                Alerts = new[] { "Low food", "Need colonist beds" },
            };
        }

        [Fact]
        public void SampleColonyReadsAsThisText()
        {
            string expected = string.Join("\n", new[]
            {
                "What you know about the colony and the map:",
                "Time: 5th of Aprimay, 5500, hour 14, spring, 2 days since landing",
                "Weather: Clear, 21C outside",
                "Stock on the map:",
                "  Wood x45",
                "  Berries x12",
                "  Granite chunk x3",
                "  Muffalo corpse",
                "Nearest trees:",
                "  Oak tree at (62,99), 5 cells away",
                "  Poplar tree at (50,95), 9 cells away",
                "  Oak tree at (59,140), 45 cells away",
                "Nearest wild plants ready to harvest:",
                "  Raspberry bush at (70,80), 19 cells away",
                "  Agave at (100,95), 41 cells away",
                "Nearest wild animals:",
                "  Hare at (60,96), 1 cell away",
                "  Muffalo at (75,95), 16 cells away, manhunter",
                "  Warg at (100,40), 69 cells away, predator, sleeping",
                "Buildings:",
                "  Campfire at (60,95)",
                "  Sleeping spot at (58,92)",
                "  Wall x4 at (63,95) (63,96) (63,97)",
                "Blueprints and frames:",
                "  Door (blueprint) at (63,99)",
                "Designations:",
                "  CutPlant x2 at (62,99) (50,95)",
                "  Hunt at (75,95)",
                "Zones:",
                "  Stockpile zone 1: 24 cells, at (56,90)",
                "  Growing zone 1: 36 cells, at (40,100)",
                "Recipes at benches:",
                "  Campfire at (60,95): cook simple meal, burn apparel",
                "  Butcher spot at (58,90): nothing you can make yet",
                "  Crafting spot at (70,95): make tribalwear, make short bow",
                "Bills:",
                "  Make tribalwear at Crafting spot: 1 left, started",
                "  Make club at Crafting spot: forever, suspended",
                "  Butcher creature at Butcher spot",
                "Your work priorities (1 is done first):",
                "  1: Firefighter, Cooking",
                "  3: Doctor",
                "  4: Hauling",
                "  off: Hunting",
                "  cannot do: Art",
                "Alerts:",
                "  Low food",
                "  Need colonist beds",
            }) + "\n";

            string text = Format(SampleColony());
            output.WriteLine(text);

            Assert.Equal(expected, text);
        }

        [Fact]
        public void ColonyWithNothingKnownSaysUnknownAndNone()
        {
            string expected = string.Join("\n", new[]
            {
                "What you know about the colony and the map:",
                "Time: unknown",
                "Weather: unknown",
                "Stock on the map:",
                "  none",
                "Nearest trees:",
                "  none within 80 cells",
                "Nearest wild plants ready to harvest:",
                "  none within 80 cells",
                "Nearest wild animals:",
                "  none within 150 cells",
                "Buildings:",
                "  none within 100 cells",
                "Blueprints and frames:",
                "  none within 100 cells",
                "Designations:",
                "  none within 100 cells",
                "Zones:",
                "  none",
                "Recipes at benches:",
                "  none",
                "Bills:",
                "  none",
                "Your work priorities (1 is done first):",
                "  none",
                "Alerts:",
                "  none",
            }) + "\n";

            Assert.Equal(expected, Format(new ColonyFacts()));
        }

        [Fact]
        public void OneDaySinceLandingIsSingular()
        {
            ColonyFacts colony = SampleColony() with { DaysSinceLanding = 1 };

            Assert.Contains("Time: 5th of Aprimay, 5500, hour 14, spring, 1 day since landing\n", Format(colony));
        }

        [Fact]
        public void PerceptionEndsWithTheColonySectionMeasuredFromTheColonistsCell()
        {
            var facts = new ColonistFacts("Snorton", 16, ColonistX, ColonistZ, "hauling steel", Array.Empty<NeedReading>())
            {
                Colony = SampleColony(),
            };

            Assert.EndsWith(Format(SampleColony()), PerceptionText.Format(facts).Replace("\r", ""));
        }

        [Fact]
        public void StockListsAtMostTheCapLargestCountsFirst()
        {
            var stock = Enumerable.Range(1, ColonyText.MostStockKinds + 5).Select(count => new StockReading("Item " + count, count)).ToArray();

            string[] lines = Block(new ColonyFacts { Stock = stock }, "Stock on the map:");

            Assert.Equal(ColonyText.MostStockKinds + 1, lines.Length);
            Assert.Equal("  and 5 more", lines[^1]);
            Assert.Equal("  Item " + (ColonyText.MostStockKinds + 5) + " x" + (ColonyText.MostStockKinds + 5), lines[0]);
        }

        [Fact]
        public void StoneChunksAreLeftOutOfTheStock()
        {
            var stock = new[]
            {
                new StockReading("Sandstone chunk", 883) { StoneChunk = true },
                new StockReading("Wood", 45),
            };

            string line = Assert.Single(Block(new ColonyFacts { Stock = stock }, "Stock on the map:"));

            Assert.Contains("Wood", line);
        }

        [Fact]
        public void TreesListAtMostTheCapNearestFirst()
        {
            string[] lines = Block(new ColonyFacts { Trees = ThingsInARow("Oak tree", ColonyText.MostTrees + 5).Reverse().ToArray() }, "Nearest trees:");

            Assert.Equal(ColonyText.MostTrees, lines.Length);
            Assert.Equal("  Oak tree at (60,95), 1 cell away", lines[0]);
            Assert.Equal("  Oak tree at (" + (ColonistX + ColonyText.MostTrees) + ",95), " + ColonyText.MostTrees + " cells away", lines[^1]);
        }

        [Fact]
        public void WildPlantsListAtMostTheCap()
        {
            string[] lines = Block(new ColonyFacts { WildPlants = ThingsInARow("Agave", ColonyText.MostWildPlants + 5) }, "Nearest wild plants ready to harvest:");

            Assert.Equal(ColonyText.MostWildPlants, lines.Length);
        }

        [Fact]
        public void WildAnimalsListAtMostTheCap()
        {
            var animals = Enumerable.Range(1, ColonyText.MostWildAnimals + 5)
                .Select(step => new AnimalReading("Hare", ColonistX + step, ColonistZ, false, false, false))
                .ToArray();

            string[] lines = Block(new ColonyFacts { WildAnimals = animals }, "Nearest wild animals:");

            Assert.Equal(ColonyText.MostWildAnimals, lines.Length);
        }

        [Fact]
        public void TreesAndWildPlantsBeyondTheirDistanceCapAreLeftOut()
        {
            var colony = new ColonyFacts
            {
                Trees = new[] { new MapThing("Oak tree", ColonistX + ColonyText.MostCellsAwayForPlants + 1, ColonistZ) },
                WildPlants = new[] { new MapThing("Agave", ColonistX, ColonistZ + ColonyText.MostCellsAwayForPlants + 1) },
            };

            Assert.Equal(new[] { "  none within 80 cells" }, Block(colony, "Nearest trees:"));
            Assert.Equal(new[] { "  none within 80 cells" }, Block(colony, "Nearest wild plants ready to harvest:"));
        }

        [Fact]
        public void TreeExactlyAtTheDistanceCapIsListed()
        {
            var colony = new ColonyFacts { Trees = new[] { new MapThing("Oak tree", ColonistX + ColonyText.MostCellsAwayForPlants, ColonistZ) } };

            Assert.Single(Block(colony, "Nearest trees:"));
        }

        [Fact]
        public void WildAnimalBeyondTheDistanceCapIsLeftOut()
        {
            var colony = new ColonyFacts
            {
                WildAnimals = new[] { new AnimalReading("Thrumbo", ColonistX + ColonyText.MostCellsAwayForAnimals + 1, ColonistZ, false, false, false) },
            };

            Assert.Equal(new[] { "  none within 150 cells" }, Block(colony, "Nearest wild animals:"));
        }

        [Fact]
        public void BuildingKindsAreCappedAndEachShowsAtMostTheCapOfCells()
        {
            var colony = new ColonyFacts
            {
                Buildings = KindsInARow(ColonyText.MostBuildingKinds + 5).Concat(ThingsInARow("Wall", ColonyText.CellsShownPerKind + 4)).ToArray(),
            };

            string[] lines = Block(colony, "Buildings:");

            Assert.Equal(ColonyText.MostBuildingKinds + 1, lines.Length);
            Assert.Equal("  and 6 more", lines[^1]);
            string wall = lines.Single(line => line.StartsWith("  Wall"));
            Assert.StartsWith("  Wall x" + (ColonyText.CellsShownPerKind + 4) + " at ", wall);
            Assert.Equal(ColonyText.CellsShownPerKind, wall.Count(character => character == '('));
        }

        [Fact]
        public void BlueprintKindsAreCapped()
        {
            string[] lines = Block(new ColonyFacts { Blueprints = KindsInARow(ColonyText.MostBlueprintKinds + 5) }, "Blueprints and frames:");

            Assert.Equal(ColonyText.MostBlueprintKinds + 1, lines.Length);
            Assert.Equal("  and 5 more", lines[^1]);
        }

        [Fact]
        public void DesignationKindsAreCapped()
        {
            string[] lines = Block(new ColonyFacts { Designations = KindsInARow(ColonyText.MostDesignationKinds + 5) }, "Designations:");

            Assert.Equal(ColonyText.MostDesignationKinds + 1, lines.Length);
            Assert.Equal("  and 5 more", lines[^1]);
        }

        [Fact]
        public void BuildingBeyondTheDistanceCapIsLeftOut()
        {
            var colony = new ColonyFacts
            {
                Buildings = new[] { new MapThing("Wall", ColonistX + ColonyText.MostCellsAwayForColonyThings + 1, ColonistZ) },
            };

            Assert.Equal(new[] { "  none within 100 cells" }, Block(colony, "Buildings:"));
        }

        [Fact]
        public void ZonesBillsAndAlertsAreCapped()
        {
            var colony = new ColonyFacts
            {
                Zones = Enumerable.Range(1, ColonyText.MostZones + 5).Select(step => new ZoneReading("Zone " + step, 10, ColonistX + step, ColonistZ)).ToArray(),
                Bills = Enumerable.Range(1, ColonyText.MostBills + 5).Select(step => new BillReading("Recipe " + step, "Bench", "1 left")).ToArray(),
                Alerts = Enumerable.Range(1, ColonyText.MostAlerts + 5).Select(step => "Alert " + step).ToArray(),
            };

            Assert.Equal(ColonyText.MostZones + 1, Block(colony, "Zones:").Length);
            Assert.Equal(ColonyText.MostBills + 1, Block(colony, "Bills:").Length);
            Assert.Equal(ColonyText.MostAlerts + 1, Block(colony, "Alerts:").Length);
            Assert.Equal("  and 5 more", Block(colony, "Zones:")[^1]);
            Assert.Equal("  and 5 more", Block(colony, "Bills:")[^1]);
            Assert.Equal("  and 5 more", Block(colony, "Alerts:")[^1]);
            Assert.Equal("  Recipe 1 at Bench: 1 left", Block(colony, "Bills:")[0]);
            Assert.Equal("  Alert 1", Block(colony, "Alerts:")[0]);
        }

        [Fact]
        public void BenchesAndTheirRecipesAreCapped()
        {
            var colony = new ColonyFacts
            {
                Benches = Enumerable.Range(1, ColonyText.MostBenchKinds + 3)
                    .Select(step => new BenchReading("Bench " + step, ColonistX + step, ColonistZ,
                        Enumerable.Range(1, ColonyText.MostRecipesPerBench + 4).Select(recipe => "recipe " + recipe).ToArray()))
                    .ToArray(),
            };

            string[] lines = Block(colony, "Recipes at benches:");

            Assert.Equal(ColonyText.MostBenchKinds + 1, lines.Length);
            Assert.Equal("  and 3 more", lines[^1]);
            Assert.StartsWith("  Bench 1 at (60,95): recipe 1, recipe 2, ", lines[0]);
            Assert.EndsWith(", recipe " + ColonyText.MostRecipesPerBench + ", and 4 more", lines[0]);
        }

        [Fact]
        public void LongLabelIsCutToTheLabelCap()
        {
            string longLabel = new string('a', ColonyText.MostLabelCharacters + 20);

            string[] lines = Block(new ColonyFacts { Alerts = new[] { longLabel } }, "Alerts:");

            Assert.Equal("  " + new string('a', ColonyText.MostLabelCharacters - 3) + "...", lines[0]);
        }

        private static MapThing[] CrowdedKinds(string label)
        {
            return Enumerable.Range(0, 1000)
                .Select(step => new MapThing(label + (step % 20), ColonistX + 60 + step % 3, ColonistZ + 60 + step % 5))
                .ToArray();
        }

        [Fact]
        public void EveryListFullOfLongLabelsStaysUnderTheSectionLimit()
        {
            string longLabel = new string('w', 200);
            var colony = new ColonyFacts
            {
                Date = "28th of Decembary, 5500",
                Hour = 23,
                Season = "permanent winter",
                DaysSinceLanding = 9999,
                Weather = longLabel,
                OutdoorCelsius = -100,
                Stock = Enumerable.Range(0, 100).Select(step => new StockReading(longLabel + step, 99999 + step)).ToArray(),
                Trees = Enumerable.Range(0, 100).Select(step => new MapThing(longLabel, ColonistX + 56, ColonistZ + 56)).ToArray(),
                WildPlants = Enumerable.Range(0, 100).Select(step => new MapThing(longLabel, ColonistX + 56, ColonistZ + 56)).ToArray(),
                WildAnimals = Enumerable.Range(0, 100).Select(step => new AnimalReading(longLabel, ColonistX + 100, ColonistZ + 100, true, true, true)).ToArray(),
                Buildings = CrowdedKinds(longLabel),
                Blueprints = CrowdedKinds(longLabel),
                Designations = CrowdedKinds(longLabel),
                Zones = Enumerable.Range(0, 100).Select(step => new ZoneReading(longLabel, 99999, 250, 250)).ToArray(),
                Benches = Enumerable.Range(0, 100).Select(step => new BenchReading(longLabel + step, 250, 250, Enumerable.Range(0, 100).Select(recipe => longLabel).ToArray())).ToArray(),
                Bills = Enumerable.Range(0, 100).Select(step => new BillReading(longLabel, longLabel, longLabel)).ToArray(),
                WorkPriorities = Enumerable.Range(0, 100).Select(step => new WorkPriorityReading(longLabel, step % 5, step % 7 == 0)).ToArray(),
                Alerts = Enumerable.Range(0, 100).Select(step => longLabel).ToArray(),
            };

            string text = Format(colony);
            output.WriteLine(text.Length + " characters");
            output.WriteLine(text);

            Assert.Equal(ColonyText.MostBuildingKinds + 1, Block(colony, "Buildings:").Length);
            Assert.True(text.Length <= ColonyText.MostSectionCharacters, text.Length + " characters is over " + ColonyText.MostSectionCharacters);
        }
    }
}
