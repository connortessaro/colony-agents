using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class BuildRoomToolTests
    {
        private static PlaceRoom Room(int x, int z, int width, int depth, params RoomDoor[] doors) =>
            new PlaceRoom(x, z, width, depth) { Doors = doors };

        private static IReadOnlyList<(int X, int Z)> Doors(RoomPlan plan) =>
            plan.Cells.Where(cell => cell.What == RoomPiece.Door).Select(cell => (cell.X, cell.Z)).ToList();

        private static PlaceRoom Parsed(string line)
        {
            bool ok = ActionText.TryParse(line, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return Assert.IsType<PlaceRoom>(action);
        }

        private static PlaceRoom OrderMade(string arguments)
        {
            bool ok = ToolCallAction.TryMake(new ToolCall("build_room", arguments), ToolSets.Overseer, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return Assert.IsType<PlaceRoom>(action);
        }

        [Fact]
        public void ADoorOnTheEastWallSitsAtItsPositionCountedFromTheSouthEnd()
        {
            RoomPlan plan = RoomRules.Plan(Room(10, 20, 3, 4, new RoomDoor(Facing.East, 2)));

            Assert.Equal(new[] { (14, 22) }, Doors(plan));
        }

        [Fact]
        public void ADoorWithoutAPositionSitsInTheMiddleOfItsWall()
        {
            Assert.Equal(new[] { (12, 25) }, Doors(RoomRules.Plan(Room(10, 20, 3, 4, new RoomDoor(Facing.North)))));
            Assert.Equal(new[] { (10, 22) }, Doors(RoomRules.Plan(Room(10, 20, 3, 4, new RoomDoor(Facing.West)))));
            Assert.Equal(new[] { (12, 20) }, Doors(RoomRules.Plan(Room(10, 20, 3, 4))));
        }

        [Fact]
        public void ARoomCanHaveSeveralDoorsAndStaysClosedElsewhere()
        {
            RoomPlan plan = RoomRules.Plan(Room(10, 20, 3, 4, new RoomDoor(Facing.South), new RoomDoor(Facing.West, 1)));

            Assert.Equal(new[] { (12, 20), (10, 21) }.OrderBy(cell => cell), Doors(plan).OrderBy(cell => cell));
            Assert.Equal(2 * 5 + 2 * 4, plan.Cells.Count);
        }

        [Fact]
        public void ADoorPositionPastTheEndOfItsWallIsRefusedWithTheRange()
        {
            string? refusal = RoomRules.ShapeRefusal(Room(10, 20, 3, 4, new RoomDoor(Facing.East, 5)));

            Assert.NotNull(refusal);
            Assert.Contains("east", refusal);
            Assert.Contains("4", refusal);
            Assert.Contains("5", refusal);
            Assert.Null(RoomRules.ShapeRefusal(Room(10, 20, 3, 4, new RoomDoor(Facing.East, 4))));
        }

        [Fact]
        public void TheLargestRoomIsTheLargestTheGameStillRoofs()
        {
            Assert.Equal(12, RoomRules.LargestInnerSide);
            Assert.Null(RoomRules.ShapeRefusal(new PlaceRoom(0, 0, 12, 12)));
            Assert.NotNull(RoomRules.ShapeRefusal(new PlaceRoom(0, 0, 13, 12)));
        }

        [Fact]
        public void ARoomPlacedAgainstAnotherSharesItsWallAndPlacesOnlyTheRest()
        {
            RoomPlan first = RoomRules.Plan(new PlaceRoom(10, 20, 3, 3));
            RoomPlan second = RoomRules.Plan(Room(14, 20, 3, 3, new RoomDoor(Facing.East)));
            var firstCells = first.Cells.Select(cell => (cell.X, cell.Z)).ToHashSet();
            List<CheckedRoomCell> checkedCells = second.Cells
                .Select(cell => new CheckedRoomCell(cell, AlreadyStands: firstCells.Contains((cell.X, cell.Z)), Refusal: null))
                .ToList();

            IReadOnlyList<RoomCell> toPlace = RoomRules.ToPlace(checkedCells);

            Assert.Equal(5, checkedCells.Count(cell => cell.AlreadyStands));
            Assert.Equal(16 - 5, toPlace.Count);
            Assert.DoesNotContain(toPlace, cell => cell.X == 14);
            Assert.Contains(toPlace, cell => cell.What == RoomPiece.Door && cell.X == 18 && cell.Z == 22);
        }

        [Fact]
        public void PlacedNamesEveryDoor()
        {
            RoomPlan plan = RoomRules.Plan(Room(10, 20, 3, 4, new RoomDoor(Facing.South), new RoomDoor(Facing.West, 1)));
            var facts = new RoomFacts(plan.Insides, plan.Cells.Select(cell => new CheckedRoomCell(cell, false, null)).ToList(),
                NobodyCanConstruct: false, NobodyHasConstructionOn: false, SkillNeeded: 0, BestSkillLevel: 5, Materials: new[] { new MaterialCount("wood", 120, 300) });

            string placed = RoomRules.Placed(facts);

            Assert.Contains("(12,20)", placed);
            Assert.Contains("(10,21)", placed);
            Assert.Contains("16 walls", placed);
            Assert.Contains("120 wood", placed);
        }

        [Fact]
        public void AToolCallCarriesDoorsAndAMaterial()
        {
            PlaceRoom room = OrderMade(@"{""x"":10,""z"":20,""width"":5,""depth"":4,""doors"":""east 2, north"",""material"":""granite blocks""}");

            Assert.Equal(new[] { new RoomDoor(Facing.East, 2), new RoomDoor(Facing.North) }, room.Doors);
            Assert.Equal("granite blocks", room.Material);
            Assert.Equal((10, 20, 5, 4), (room.CornerX, room.CornerZ, room.InnerWidth, room.InnerDepth));
        }

        [Fact]
        public void DoorsThatAreNotSidesAreWrongArguments()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("build_room", @"{""x"":10,""z"":20,""width"":5,""depth"":4,""doors"":""up""}"), ToolSets.Overseer, out _, out string error));
            Assert.Contains("doors", error);
        }

        [Fact]
        public void TheHotkeyLineReadsDoorsThenTheMaterial()
        {
            PlaceRoom room = Parsed("build_room 10 20 5 4 east 2 north granite blocks");

            Assert.Equal(new[] { new RoomDoor(Facing.East, 2), new RoomDoor(Facing.North) }, room.Doors);
            Assert.Equal("granite blocks", room.Material);
            Assert.Equal("granite blocks", Parsed("build_room 10 20 5 4 granite blocks").Material);
            Assert.Empty(Parsed("build_room 10 20 5 4 steel").Doors);
        }

        [Fact]
        public void TheLineOfARoomParsesBackToTheSameRoom()
        {
            PlaceRoom room = Room(10, 20, 5, 4, new RoomDoor(Facing.East, 2), new RoomDoor(Facing.North)) with { Material = "steel" };

            PlaceRoom again = Parsed(room.Line);

            Assert.Equal(room.Line, again.Line);
            Assert.Equal(room.Doors, again.Doors);
            Assert.Equal("steel", again.Material);
        }
    }
}
