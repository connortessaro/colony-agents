using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class BuildRulesTests
    {
        private static BuildFacts Wall(int woodOnMap) => new BuildFacts(
            Label: "wall", CellX: 3, CellZ: 4, CellRefusal: null, NeedsBuilding: true,
            NobodyCanConstruct: false, NobodyHasConstructionOn: false, SkillNeeded: 0, BestSkillLevel: 5,
            Materials: new[] { new MaterialCount("wood", Needed: 5, OnMap: woodOnMap) });

        private static BuildFacts SleepingSpot() => new BuildFacts(
            Label: "sleeping spot", CellX: 3, CellZ: 4, CellRefusal: null, NeedsBuilding: false,
            NobodyCanConstruct: true, NobodyHasConstructionOn: true, SkillNeeded: 0, BestSkillLevel: 0,
            Materials: new MaterialCount[0]);

        [Fact]
        public void ACellTheGameRefusesNamesTheNearestCellWhereTheBuildingFits()
        {
            string? refusal = BuildRules.Refusal(Wall(woodOnMap: 50) with { CellRefusal = "Interaction spot is blocked by slate chunk.", NearestFit = new MapCell(6, 4) });

            Assert.NotNull(refusal);
            Assert.Contains("(3,4)", refusal);
            Assert.Contains("slate chunk", refusal);
            Assert.Contains("fits is (6,4)", refusal);
        }

        [Fact]
        public void ACellTheGameRefusesGivesTheGameReason()
        {
            Assert.Equal("cannot place a wall at (3,4): space already occupied",
                BuildRules.Refusal(Wall(woodOnMap: 50) with { CellRefusal = "Space already occupied." }));
            Assert.Equal("cannot place a wall at (3,4)",
                BuildRules.Refusal(Wall(woodOnMap: 50) with { CellRefusal = "" }));
        }

        [Fact]
        public void AWallThatWouldBlockADoorIsRefusedWithTheDoorAndTheWall()
        {
            var blockedDoor = new BlockedDoor(new MapCell(3, 5), new[] { new MapCell(3, 4) });

            string? refusal = BuildRules.Refusal(Wall(woodOnMap: 50) with { BlocksDoor = blockedDoor });

            Assert.NotNull(refusal);
            Assert.Contains("(3,5)", refusal);
            Assert.Contains("(3,4)", refusal);
        }

        [Fact]
        public void AColonyWhereNobodyCanConstructIsRefused()
        {
            Assert.Equal("nobody in the colony can do Construction work, so nobody can build a wall",
                BuildRules.Refusal(Wall(woodOnMap: 50) with { NobodyCanConstruct = true }));
        }

        [Fact]
        public void TooLowAConstructionSkillIsRefusedWithBothNumbers()
        {
            Assert.Equal("nobody in the colony has the Construction skill for a wall: it needs 4, the best is 2",
                BuildRules.Refusal(Wall(woodOnMap: 50) with { SkillNeeded = 4, BestSkillLevel = 2 }));
            Assert.Null(BuildRules.Refusal(Wall(woodOnMap: 50) with { SkillNeeded = 4, BestSkillLevel = 4 }));
        }

        [Fact]
        public void MissingMaterialsAreRefusedWithWhatIsNeededAndWhatIsThere()
        {
            Assert.Equal("a wall needs 5 wood and the map has 0 wood the colony can use",
                BuildRules.Refusal(Wall(woodOnMap: 0)));
            Assert.Null(BuildRules.Refusal(Wall(woodOnMap: 5)));
        }

        [Fact]
        public void EveryMissingMaterialIsNamed()
        {
            BuildFacts twoShort = Wall(woodOnMap: 0) with
            {
                Materials = new[] { new MaterialCount("wood", 20, 3), new MaterialCount("steel", 10, 10), new MaterialCount("cloth", 4, 1) },
            };
            Assert.Equal("a wall needs 20 wood and 4 cloth and the map has 3 wood and 1 cloth the colony can use", BuildRules.Refusal(twoShort));
        }

        [Fact]
        public void SomethingThatNeedsNoBuildingIgnoresConstruction()
        {
            Assert.Null(BuildRules.Refusal(SleepingSpot()));
        }

        [Fact]
        public void PlacedSaysWhatWasPlacedAndWhatHappensNext()
        {
            Assert.Equal("placed a sleeping spot at (3,4)", BuildRules.Placed(SleepingSpot()));
            Assert.Equal("placed a blueprint for a wall at (3,4) needing 5 wood; colonists build it as Construction work",
                BuildRules.Placed(Wall(woodOnMap: 5)));
            Assert.Equal("placed a blueprint for a wall at (3,4) needing 5 wood; nobody has Construction work on yet; set_work_priority turns it on",
                BuildRules.Placed(Wall(woodOnMap: 5) with { NobodyHasConstructionOn = true }));
        }

        [Fact]
        public void PlacedNamesTheFacingAndTheCellsABiggerBuildingCovers()
        {
            BuildFacts bed = Wall(woodOnMap: 50) with { Label = "bed", Facing = Facing.South, Covers = new CellBox(3, 3, 3, 4) };

            string placed = BuildRules.Placed(bed);

            Assert.Contains("south", placed);
            Assert.Contains("(3,3)", placed);
            Assert.Contains("(3,4)", placed);
            Assert.DoesNotContain("south", BuildRules.Placed(Wall(woodOnMap: 50)));
        }

        [Fact]
        public void ALabelStartingWithAVowelTakesAn()
        {
            Assert.Contains("an electric stove", BuildRules.Placed(Wall(woodOnMap: 50) with { Label = "electric stove" }));
        }
    }
}
