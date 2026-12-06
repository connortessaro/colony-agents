using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class RoomRulesTests
    {
        private static readonly PlaceRoom ThreeByThree = new PlaceRoom(10, 20, 3, 3);

        private static IReadOnlyList<CheckedRoomCell> AllOpen(PlaceRoom room) =>
            RoomRules.Plan(room).Cells.Select(cell => new CheckedRoomCell(cell, AlreadyStands: false, Refusal: null)).ToList();

        private static RoomFacts Facts(IReadOnlyList<CheckedRoomCell> cells, int woodNeeded = 100, int woodOnMap = 300) => new RoomFacts(
            new[] { new CellSpan(11, 21, 13, 23) }, cells,
            NobodyCanConstruct: false, NobodyHasConstructionOn: false, SkillNeeded: 0, BestSkillLevel: 5,
            Materials: new[] { new MaterialCount("wood", woodNeeded, woodOnMap) });

        private static IReadOnlyList<CheckedRoomCell> Blocked(params (int X, int Z)[] blocked) =>
            AllOpen(ThreeByThree).Select(cell => blocked.Contains((cell.Cell.X, cell.Cell.Z)) ? cell with { Refusal = "Space already occupied." } : cell).ToList();

        [Fact]
        public void TheCellsAreTheWholeRingAroundTheInnerArea()
        {
            IReadOnlyList<RoomCell> cells = RoomRules.Plan(ThreeByThree).Cells;

            Assert.Equal(16, cells.Count);
            Assert.Equal(16, cells.Select(cell => (cell.X, cell.Z)).Distinct().Count());
            foreach (RoomCell cell in cells)
            {
                Assert.InRange(cell.X, 10, 14);
                Assert.InRange(cell.Z, 20, 24);
                Assert.True(cell.X == 10 || cell.X == 14 || cell.Z == 20 || cell.Z == 24, "(" + cell.X + "," + cell.Z + ") is inside the room");
            }
        }

        [Fact]
        public void AWiderRoomHasARingSizedToItsSides()
        {
            IReadOnlyList<RoomCell> cells = RoomRules.Plan(new PlaceRoom(0, 0, 4, 6)).Cells;

            Assert.Equal(2 * (4 + 2) + 2 * 6, cells.Count);
            Assert.Contains(cells, cell => cell.X == 5 && cell.Z == 7);
            Assert.DoesNotContain(cells, cell => cell.X == 1 && cell.Z == 1);
        }

        [Fact]
        public void ExactlyOneCellIsADoorInTheMiddleOfTheLowZWall()
        {
            List<RoomCell> doors = RoomRules.Plan(ThreeByThree).Cells.Where(cell => cell.What == RoomPiece.Door).ToList();

            RoomCell door = Assert.Single(doors);
            Assert.Equal((12, 20), (door.X, door.Z));
            Assert.All(RoomRules.Plan(ThreeByThree).Cells.Where(cell => cell.What != RoomPiece.Door), cell => Assert.Equal(RoomPiece.Wall, cell.What));
        }

        [Fact]
        public void SidesOutsideTheAllowedRangeAreRefusedWithTheRange()
        {
            string? tooNarrow = RoomRules.ShapeRefusal(new PlaceRoom(0, 0, 2, 5));
            string? tooDeep = RoomRules.ShapeRefusal(new PlaceRoom(0, 0, 5, 13));

            Assert.NotNull(tooNarrow);
            Assert.Contains("width", tooNarrow);
            Assert.Contains(RoomRules.SmallestInnerSide.ToString(), tooNarrow);
            Assert.Contains(RoomRules.LargestInnerSide.ToString(), tooNarrow);
            Assert.NotNull(tooDeep);
            Assert.Contains("depth", tooDeep);
            Assert.Null(RoomRules.ShapeRefusal(new PlaceRoom(0, 0, RoomRules.SmallestInnerSide, RoomRules.LargestInnerSide)));
        }

        [Fact]
        public void ABlockedCellIsRefusedWithItsCellAndTheGameReason()
        {
            string? refusal = RoomRules.Refusal(Facts(Blocked((11, 24))));

            Assert.NotNull(refusal);
            Assert.Contains("(11,24)", refusal);
            Assert.Contains("wall", refusal);
            Assert.Contains("space already occupied", refusal);
        }

        [Fact]
        public void ARoomWhoseWallWouldBlockADoorIsRefusedWithTheDoorAndTheWall()
        {
            var blockedDoor = new BlockedDoor(new MapCell(12, 25), new[] { new MapCell(12, 24) });

            string? refusal = RoomRules.Refusal(Facts(AllOpen(ThreeByThree)) with { BlocksDoor = blockedDoor });

            Assert.NotNull(refusal);
            Assert.Contains("(12,25)", refusal);
            Assert.Contains("(12,24)", refusal);
        }

        [Fact]
        public void ManyBlockedCellsNameThreeAndCountTheRest()
        {
            string[] blockedCells = { "(10,20)", "(11,20)", "(13,20)", "(14,20)", "(10,21)" };
            string? refusal = RoomRules.Refusal(Facts(Blocked((10, 20), (11, 20), (13, 20), (14, 20), (10, 21))));

            Assert.NotNull(refusal);
            Assert.Equal(3, blockedCells.Count(cell => refusal.Contains(cell)));
            Assert.Contains("2 more", refusal);
        }

        [Fact]
        public void CellsThatAlreadyStandAreNotPlacedAgain()
        {
            IReadOnlyList<CheckedRoomCell> cells = AllOpen(ThreeByThree)
                .Select(cell => cell.Cell.Z == 24 ? cell with { AlreadyStands = true } : cell).ToList();

            Assert.Equal(16 - 5, RoomRules.ToPlace(cells).Count);
            Assert.Null(RoomRules.Refusal(Facts(cells)));
            Assert.Contains("10 walls", RoomRules.Placed(Facts(cells)));
        }

        [Fact]
        public void ARoomThatAlreadyStandsIsNotRefusedAndPlacesNothing()
        {
            IReadOnlyList<CheckedRoomCell> cells = AllOpen(ThreeByThree).Select(cell => cell with { AlreadyStands = true }).ToList();

            Assert.Empty(RoomRules.ToPlace(cells));
            Assert.Null(RoomRules.Refusal(Facts(cells, woodOnMap: 0) with { NobodyCanConstruct = true }));
            Assert.Contains("(11,21)", RoomRules.Placed(Facts(cells)));
        }

        [Fact]
        public void MissingMaterialsAreRefusedWithWhatIsNeededAndWhatIsThere()
        {
            string? refusal = RoomRules.Refusal(Facts(AllOpen(ThreeByThree), woodNeeded: 100, woodOnMap: 40));

            Assert.NotNull(refusal);
            Assert.Contains("100 wood", refusal);
            Assert.Contains("40 wood", refusal);
            Assert.Null(RoomRules.Refusal(Facts(AllOpen(ThreeByThree), woodNeeded: 100, woodOnMap: 100)));
        }

        [Fact]
        public void AColonyWhereNobodyCanConstructIsRefused()
        {
            string? refusal = RoomRules.Refusal(Facts(AllOpen(ThreeByThree)) with { NobodyCanConstruct = true });

            Assert.NotNull(refusal);
            Assert.Contains("Construction", refusal);
        }

        [Fact]
        public void TooLowAConstructionSkillIsRefusedWithBothNumbers()
        {
            string? refusal = RoomRules.Refusal(Facts(AllOpen(ThreeByThree)) with { SkillNeeded = 4, BestSkillLevel = 2 });

            Assert.NotNull(refusal);
            Assert.Contains("4", refusal);
            Assert.Contains("2", refusal);
        }

        [Fact]
        public void PlacedNamesTheWallsTheDoorTheInnerCellsTheMaterialsAndTheRoof()
        {
            string placed = RoomRules.Placed(Facts(AllOpen(ThreeByThree)));

            Assert.Contains("15 walls", placed);
            Assert.Contains("(12,20)", placed);
            Assert.Contains("(11,21)", placed);
            Assert.Contains("(13,23)", placed);
            Assert.Contains("100 wood", placed);
            Assert.Contains("roof", placed);
        }

        [Fact]
        public void PlacedSaysHowToTurnConstructionOnWhenNobodyHasIt()
        {
            Assert.Contains("set_work", RoomRules.Placed(Facts(AllOpen(ThreeByThree)) with { NobodyHasConstructionOn = true }));
            Assert.DoesNotContain("set_work", RoomRules.Placed(Facts(AllOpen(ThreeByThree))));
        }

        [Fact]
        public void ShelterSaysWhenThereIsNoRoofedRoom()
        {
            Assert.Contains("no roofed room", ShelterText.Line(new RoomReading[0]));
            Assert.Contains("no roofed room", ShelterText.Line(new[] { new RoomReading(9, 4, 11, 21, 13, 23) }));
        }

        [Fact]
        public void ShelterNamesARoofedRoomsSizeAndPlace()
        {
            string line = ShelterText.Line(new[] { new RoomReading(9, 9, 11, 21, 13, 23) });

            Assert.DoesNotContain("no roofed room", line);
            Assert.Contains("9 cells", line);
            Assert.Contains("(11,21)", line);
            Assert.Contains("(13,23)", line);
        }

        [Fact]
        public void ShelterCountsTheRoofedCellsOfAnUnfinishedRoof()
        {
            string line = ShelterText.Line(new[] { new RoomReading(9, 4, 11, 21, 13, 23) });

            Assert.Contains("4 of 9", line);
            Assert.Contains("(11,21)", line);
        }
    }
}
