using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class BuildCatalogTests
    {
        private static readonly BuildLock NotResearched = new BuildLock(new[] { "microelectronics basics" }, Array.Empty<string>());

        private static readonly BuildableName[] Names =
        {
            new BuildableName("campfire", null),
            new BuildableName("passive cooler", null),
            new BuildableName("fueled stove", null),
            new BuildableName("electric stove", null),
            new BuildableName("simple research bench", null),
            new BuildableName("hi-tech research bench", NotResearched),
            new BuildableName("bed", null),
        };

        private static string Refusal(string asked, BuildableName[]? names = null)
        {
            return Assert.IsType<BuildingRefused>(BuildCatalog.PickBuilding(asked, names ?? Names)).Reason;
        }

        private static string Found(string asked)
        {
            return Assert.IsType<BuildingFound>(BuildCatalog.PickBuilding(asked, Names)).Label;
        }

        private static MaterialChoice Choice(string stuff, int needed, int onMap, bool usedWithoutAsking = true)
        {
            return new MaterialChoice(stuff, usedWithoutAsking, new[] { new MaterialCount(stuff, needed, onMap) });
        }

        private static Buildable Bed(params MaterialChoice[] choices)
        {
            return new Buildable("bed", "furniture", 45, Array.Empty<MaterialAmount>(), "wood", choices);
        }

        private static Buildable FueledStove(int steelOnMap)
        {
            return new Buildable("fueled stove", "production", 0, new[] { new MaterialAmount("steel", 80) }, "",
                new[] { new MaterialChoice("", true, new[] { new MaterialCount("steel", 80, steelOnMap) }) });
        }

        private static Buildable CraftingSpot()
        {
            return new Buildable("crafting spot", "production", 0, Array.Empty<MaterialAmount>(), "",
                new[] { new MaterialChoice("", true, Array.Empty<MaterialCount>()) });
        }

        private static MaterialChoice Picked(Buildable building, string asked = "")
        {
            return Assert.IsType<MaterialFound>(BuildCatalog.PickMaterial(building, asked)).Choice;
        }

        private static string MaterialRefusal(Buildable building, string asked)
        {
            return Assert.IsType<MaterialRefused>(BuildCatalog.PickMaterial(building, asked)).Reason;
        }

        [Fact]
        public void ABuildingIsFoundByItsLabelInAnySpelling()
        {
            Assert.Equal("passive cooler", Found("Passive_Cooler"));
            Assert.Equal("campfire", Found("campfire"));
        }

        [Fact]
        public void AnUnknownBuildingNamesCloseMatches()
        {
            string refusal = Refusal("pasive coler");
            Assert.Contains("pasive coler", refusal);
            Assert.Contains("passive cooler", refusal);
        }

        [Fact]
        public void APartOfSeveralLabelsNamesThemAll()
        {
            string refusal = Refusal("stove");
            Assert.Contains("fueled stove", refusal);
            Assert.Contains("electric stove", refusal);
        }

        [Fact]
        public void APartOfSeveralLabelsPicksTheOnlyOneThatCanBeBuiltNow()
        {
            Assert.Equal("simple research bench", Found("research bench"));
        }

        [Fact]
        public void ABuildingThatNeedsResearchNamesTheResearch()
        {
            string refusal = Refusal("hi-tech research bench");
            Assert.Contains("hi-tech research bench", refusal);
            Assert.Contains("microelectronics basics", refusal);
        }

        [Fact]
        public void ABuildingThatNeedsAnotherBuildingNamesIt()
        {
            var names = new[] { new BuildableName("hydroponics basin", new BuildLock(Array.Empty<string>(), new[] { "sun lamp" })) };
            Assert.Contains("sun lamp", Refusal("hydroponics basin", names));
        }

        [Fact]
        public void ABuildingTheGameHidesForAnotherReasonIsStillRefusedByName()
        {
            var names = new[] { new BuildableName("mortar", new BuildLock(Array.Empty<string>(), Array.Empty<string>())) };
            Assert.Contains("mortar", Refusal("mortar", names));
        }

        [Fact]
        public void TheSameLabelTwiceIsFoundWhenEitherCanBeBuilt()
        {
            var names = new[] { new BuildableName("bed", NotResearched), new BuildableName("bed", null) };
            Assert.Equal("bed", Assert.IsType<BuildingFound>(BuildCatalog.PickBuilding("bed", names)).Label);
        }

        [Fact]
        public void WithoutAMaterialTheGameDefaultIsUsedWhenTheColonyHasEnough()
        {
            Buildable bed = Bed(Choice("wood", 45, 50), Choice("steel", 45, 500));
            Assert.Equal("wood", Picked(bed).Stuff);
        }

        [Fact]
        public void WithoutEnoughOfTheDefaultTheMostStockedMaterialWithEnoughIsUsed()
        {
            Buildable bed = Bed(Choice("wood", 45, 10), Choice("granite blocks", 45, 60), Choice("steel", 45, 300));
            Assert.Equal("steel", Picked(bed).Stuff);
        }

        [Fact]
        public void APreciousMaterialIsNeverUsedWithoutBeingAsked()
        {
            Buildable bed = Bed(Choice("wood", 45, 10), Choice("gold", 45, 900, usedWithoutAsking: false));
            Assert.Equal("wood", Picked(bed).Stuff);
            Assert.Equal("gold", Picked(bed, "gold").Stuff);
        }

        [Fact]
        public void WithoutEnoughOfAnyMaterialTheDefaultIsPickedSoTheShortageIsReported()
        {
            Buildable bed = Bed(Choice("steel", 45, 30), Choice("wood", 45, 10));
            Assert.Equal("wood", Picked(bed).Stuff);
        }

        [Fact]
        public void AnAskedMaterialIsMatchedLikeALabel()
        {
            Buildable bed = Bed(Choice("wood", 45, 10), Choice("granite blocks", 45, 60));
            Assert.Equal("granite blocks", Picked(bed, "granite").Stuff);
        }

        [Fact]
        public void AMaterialTheBuildingCannotBeMadeOfIsRefusedWithMaterialsTheColonyHas()
        {
            Buildable bed = Bed(Choice("wood", 45, 10), Choice("granite blocks", 45, 60), Choice("jade", 45, 0));
            string refusal = MaterialRefusal(bed, "cloth");
            Assert.Contains("cloth", refusal);
            Assert.Contains("granite blocks", refusal);
            Assert.Contains("wood", refusal);
        }

        [Fact]
        public void ABuildingWithoutStuffIgnoresTheAskedMaterial()
        {
            Assert.Equal("", Picked(FueledStove(steelOnMap: 100), "wood").Stuff);
        }

        [Fact]
        public void TheSectionGroupsBuildingsByCategoryWithTheirCost()
        {
            string section = BuildCatalog.Section(new[] { Bed(Choice("wood", 45, 50)), CraftingSpot(), FueledStove(steelOnMap: 100) }, Array.Empty<MaterialAmount>());
            string[] lines = section.Split('\n');

            string furniture = Assert.Single(lines, line => line.Contains("furniture"));
            Assert.Contains("bed 45", furniture);
            string production = Assert.Single(lines, line => line.Contains("production"));
            Assert.Contains("crafting spot", production);
            Assert.Contains("fueled stove 80 steel", production);
        }

        [Fact]
        public void TheSectionMarksABuildingTheColonyLacksMaterialFor()
        {
            string lacking = BuildCatalog.Section(new[] { FueledStove(steelOnMap: 10) }, Array.Empty<MaterialAmount>());
            string enough = BuildCatalog.Section(new[] { FueledStove(steelOnMap: 100) }, Array.Empty<MaterialAmount>());

            Assert.Contains("fueled stove 80 steel*", lacking);
            Assert.DoesNotContain("fueled stove 80 steel*", enough);
        }

        [Fact]
        public void TheSectionListsTheMostStockedStuffWithCounts()
        {
            MaterialAmount[] stuff = Enumerable.Range(1, BuildCatalog.MostStuffShown + 2).Select(count => new MaterialAmount("stuff" + count, count * 10)).ToArray();

            string section = BuildCatalog.Section(Array.Empty<Buildable>(), stuff);

            Assert.Contains("stuff" + (BuildCatalog.MostStuffShown + 2) + " " + (BuildCatalog.MostStuffShown + 2) * 10, section);
            Assert.DoesNotContain("stuff1 10", section);
        }
    }
}
