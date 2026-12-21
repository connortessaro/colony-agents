using System;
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
            new[] { new CellBox(11, 21, 13, 23) }, cells,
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

        private static readonly BuildingOnRing Bench = new BuildingOnRing("simple research bench", "simple research benches", new CellBox(125, 110, 127, 112));
        private static readonly BuildingOnRing Stove = new BuildingOnRing("fueled stove", "fueled stoves", new CellBox(123, 109, 125, 110));

        private static BuildingOnRing Bed(int x) => new BuildingOnRing("bed", "beds", new CellBox(x, 113, x, 114));

        private static Dictionary<(int X, int Z), RingSpot> StanleysYard()
        {
            var yard = new Dictionary<(int X, int Z), RingSpot>();
            void Blocks(BuildingOnRing building, params (int X, int Z)[] cells)
            {
                foreach ((int X, int Z) cell in cells)
                    yard[cell] = building;
            }
            Blocks(Bench, (125, 111), (126, 111), (127, 111), (125, 112), (126, 112), (127, 112), (126, 110));
            Blocks(Stove, (123, 110), (124, 110), (125, 110), (124, 109));
            foreach (int x in new[] { 123, 125, 127 })
                Blocks(Bed(x), (x, 113), (x, 114));
            return yard;
        }

        private static Func<RoomCell, RingSpot> SpotsIn(IReadOnlyDictionary<(int X, int Z), RingSpot> blocked) =>
            cell => blocked.TryGetValue((cell.X, cell.Z), out RingSpot? spot) ? spot : new FreeRingSpot();

        private static (int, int, int, int) Shape(PlaceRoom room) => (room.CornerX, room.CornerZ, room.InnerWidth, room.InnerDepth);

        [Fact]
        public void WallsOnTheBenchGrowAroundItThenAroundTheStoveAndItsWorkSpot()
        {
            var asked = new PlaceRoom(121, 111, 8, 5) { Doors = new[] { new RoomDoor(Facing.South, 4) }, Material = "wood" };

            WallingIn walling = RoomRules.WallIn(asked, SpotsIn(StanleysYard()))!;

            Assert.Equal((121, 108, 8, 8), Shape(walling.Room));
            Assert.Equal(new RoomDoor(Facing.South, 4), Assert.Single(walling.Room.Doors));
            Assert.Equal(new[] { Bench, Stove }, walling.TakenIn);
        }

        [Fact]
        public void TheBiggerRoomLeavesItsMaterialToTheToolBecauseItNeedsMoreThanTheAskedRoom()
        {
            var asked = new PlaceRoom(121, 111, 8, 5) { Material = "wood" };

            Assert.Equal("", RoomRules.WallIn(asked, SpotsIn(StanleysYard()))!.Room.Material);
        }

        [Fact]
        public void WallsOnThreeBedsTakeInTheBedsTheBenchAndTheStove()
        {
            WallingIn walling = RoomRules.WallIn(new PlaceRoom(121, 113, 8, 5), SpotsIn(StanleysYard()))!;

            Assert.Equal((121, 108, 8, 10), Shape(walling.Room));
            Assert.Equal(new[] { Bed(123), Bed(125), Bed(127), Bench, Stove }, walling.TakenIn);
        }

        [Fact]
        public void UnbuildableGroundOnTheGrownRingGivesNoBiggerRoom()
        {
            Dictionary<(int X, int Z), RingSpot> yard = StanleysYard();
            yard[(130, 108)] = new UnbuildableRingSpot();

            Assert.Null(RoomRules.WallIn(new PlaceRoom(121, 111, 8, 5), SpotsIn(yard)));
        }

        [Fact]
        public void ARoomThatWouldPassTheLargestSideGivesNoBiggerRoom()
        {
            Assert.Null(RoomRules.WallIn(new PlaceRoom(121, 111, 8, RoomRules.LargestInnerSide - 1), SpotsIn(StanleysYard())));
        }

        [Fact]
        public void ARoomWithNothingInTheWayGivesNoBiggerRoom()
        {
            Assert.Null(RoomRules.WallIn(ThreeByThree, SpotsIn(new Dictionary<(int X, int Z), RingSpot>())));
        }

        [Fact]
        public void ADoorKeepsItsCellWhenTheRoomGrowsPastItsWallsStart()
        {
            var asked = ThreeByThree with { Doors = new[] { new RoomDoor(Facing.North, 2) } };
            var shed = new BuildingOnRing("shed", "sheds", new CellBox(8, 22, 10, 22));

            WallingIn walling = RoomRules.WallIn(asked, SpotsIn(new Dictionary<(int X, int Z), RingSpot> { [(10, 22)] = shed }))!;

            Assert.Equal((7, 20, 6, 3), Shape(walling.Room));
            RoomCell door = Assert.Single(RoomRules.Plan(walling.Room).Cells, cell => cell.What == RoomPiece.Door);
            Assert.Equal((12, 24), (door.X, door.Z));
        }

        [Fact]
        public void ABuildingThatDoesNotTakeItsOwnRingCellIsAProgrammingError()
        {
            var elsewhere = new BuildingOnRing("bed", "beds", new CellBox(0, 0, 0, 1));

            Assert.Throws<ArgumentException>(() => RoomRules.WallIn(ThreeByThree, SpotsIn(new Dictionary<(int X, int Z), RingSpot> { [(12, 20)] = elsewhere })));
        }

        [Fact]
        public void ABiggerRoomIsAlwaysOpenAllAroundHoldsTheAskedRoomAndNeedsNoFurtherGrowth()
        {
            var random = new Random(11);
            int grown = 0;
            for (int layout = 0; layout < 2000; layout++)
            {
                var asked = new PlaceRoom(0, 0, random.Next(3, 9), random.Next(3, 9));
                var yard = new Dictionary<(int X, int Z), RingSpot>();
                for (int each = random.Next(0, 7); each > 0; each--)
                {
                    int minX = random.Next(-4, 12);
                    int minZ = random.Next(-4, 12);
                    var building = new BuildingOnRing("crate", "crates", new CellBox(minX, minZ, minX + random.Next(0, 3), minZ + random.Next(0, 2)));
                    for (int x = building.Takes.MinX; x <= building.Takes.MaxX; x++)
                        for (int z = building.Takes.MinZ; z <= building.Takes.MaxZ; z++)
                            yard[(x, z)] = building;
                }
                for (int each = random.Next(0, 3); each > 0; each--)
                    yard[(random.Next(-6, 16), random.Next(-6, 16))] = new UnbuildableRingSpot();

                WallingIn? walling = RoomRules.WallIn(asked, SpotsIn(yard));
                bool askedRingIsOpen = RoomRules.Plan(asked).Cells.All(cell => !yard.ContainsKey((cell.X, cell.Z)));
                if (askedRingIsOpen)
                    Assert.Null(walling);
                if (walling == null)
                    continue;
                grown++;
                Assert.Null(RoomRules.ShapeRefusal(walling.Room));
                Assert.All(RoomRules.Plan(walling.Room).Cells, cell => Assert.IsType<FreeRingSpot>(SpotsIn(yard)(cell)));
                CellBox inside = RoomRules.Plan(walling.Room).Insides.Single();
                CellBox askedInside = RoomRules.Plan(asked).Insides.Single();
                Assert.True(inside.MinX <= askedInside.MinX && inside.MinZ <= askedInside.MinZ && inside.MaxX >= askedInside.MaxX && inside.MaxZ >= askedInside.MaxZ);
                Assert.NotEmpty(walling.TakenIn);
                Assert.Equal(walling.TakenIn.Count, walling.TakenIn.Distinct().Count());
                Assert.Null(RoomRules.WallIn(walling.Room, SpotsIn(yard)));
            }
            Assert.InRange(grown, 100, 2000);
        }

        [Fact]
        public void ARefusalForBuildingsInTheWayNamesThemCountedAndTheRoomThatFitsAroundThem()
        {
            var asked = new PlaceRoom(121, 113, 8, 5);
            WallingIn walling = RoomRules.WallIn(asked, SpotsIn(StanleysYard()))!;
            List<CheckedRoomCell> cells = RoomRules.Plan(asked).Cells
                .Select(cell => new CheckedRoomCell(cell, AlreadyStands: false, Refusal: cell.Z == 113 && cell.X % 2 == 1 && cell.X >= 123 && cell.X <= 127 ? "Space already occupied." : null))
                .ToList();

            string refusal = RoomRules.Refusal(Facts(cells) with { WallsIn = walling })!;

            Assert.Contains("(123,113)", refusal);
            Assert.Contains("build_room 121 108 8 10", refusal);
            Assert.Contains("3 beds", refusal);
            Assert.Contains("simple research bench", refusal);
            Assert.Contains("fueled stove", refusal);
            Assert.DoesNotContain("build_room", RoomRules.Refusal(Facts(cells))!);
        }
    }
}
