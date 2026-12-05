using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class BuildRoomRowToolTests
    {
        private static readonly PlaceRoomRow ThreeBedrooms = new PlaceRoomRow(10, 20, 3, 3, 3, Facing.South);

        private static IReadOnlyList<(int X, int Z)> Doors(RoomPlan plan) =>
            plan.Cells.Where(cell => cell.What == RoomPiece.Door).Select(cell => (cell.X, cell.Z)).OrderBy(cell => cell).ToList();

        private static RoomFacts Facts(RoomPlan plan, IReadOnlyList<CheckedRoomCell> cells) => new RoomFacts(plan.Insides, cells,
            NobodyCanConstruct: false, NobodyHasConstructionOn: false, SkillNeeded: 0, BestSkillLevel: 5, Materials: new[] { new MaterialCount("wood", 220, 500) });

        [Fact]
        public void RoomsWithDoorsFacingSouthRunEastAndShareTheirSideWalls()
        {
            RoomPlan plan = RoomRules.Plan(ThreeBedrooms);

            Assert.Equal(new[] { (12, 20), (16, 20), (20, 20) }, Doors(plan));
            Assert.Equal(2 * 13 + 2 * 3 + 2 * 3, plan.Cells.Count);
            Assert.Equal(plan.Cells.Count, plan.Cells.Select(cell => (cell.X, cell.Z)).Distinct().Count());
            Assert.Equal(new[] { new CellSpan(11, 21, 13, 23), new CellSpan(15, 21, 17, 23), new CellSpan(19, 21, 21, 23) }, plan.Insides);
        }

        [Fact]
        public void EveryRoomOfARowIsClosedByWallsAndDoors()
        {
            RoomPlan plan = RoomRules.Plan(ThreeBedrooms);
            var cells = plan.Cells.Select(cell => (cell.X, cell.Z)).ToHashSet();

            foreach (CellSpan inside in plan.Insides)
            {
                for (int x = inside.FromX - 1; x <= inside.ToX + 1; x++)
                {
                    for (int z = inside.FromZ - 1; z <= inside.ToZ + 1; z++)
                    {
                        bool inner = x >= inside.FromX && x <= inside.ToX && z >= inside.FromZ && z <= inside.ToZ;
                        Assert.Equal(!inner, cells.Contains((x, z)));
                    }
                }
            }
        }

        [Fact]
        public void RoomsWithDoorsFacingEastRunNorth()
        {
            RoomPlan plan = RoomRules.Plan(new PlaceRoomRow(10, 20, 3, 3, 3, Facing.East));

            Assert.Equal(new[] { (14, 22), (14, 26), (14, 30) }, Doors(plan));
            Assert.Equal(new CellSpan(11, 29, 13, 31), plan.Insides[2]);
        }

        [Fact]
        public void TheCountAndSizesOutsideTheirRangesAreRefusedWithTheRange()
        {
            string? none = RoomRules.ShapeRefusal(ThreeBedrooms with { Count = 0 });
            string? tooMany = RoomRules.ShapeRefusal(ThreeBedrooms with { Count = RoomRules.MostRoomsInARow + 1 });
            string? tooSmall = RoomRules.ShapeRefusal(ThreeBedrooms with { InnerWidth = 2 });

            Assert.NotNull(none);
            Assert.Contains(RoomRules.MostRoomsInARow.ToString(), none);
            Assert.NotNull(tooMany);
            Assert.Contains(RoomRules.MostRoomsInARow.ToString(), tooMany);
            Assert.NotNull(tooSmall);
            Assert.Contains("width", tooSmall);
            Assert.Null(RoomRules.ShapeRefusal(ThreeBedrooms));
        }

        [Fact]
        public void ARowThatRunsOffTheMapNamesTheCellsPastTheEdge()
        {
            RoomPlan plan = RoomRules.Plan(ThreeBedrooms);
            List<CheckedRoomCell> cells = plan.Cells
                .Select(cell => new CheckedRoomCell(cell, false, cell.X > 21 ? "it is outside the map" : null))
                .ToList();

            string? refusal = RoomRules.Refusal(Facts(plan, cells));

            Assert.NotNull(refusal);
            Assert.Contains("(22,20)", refusal);
            Assert.Contains("outside the map", refusal);
            Assert.Contains("2 more", refusal);
        }

        [Fact]
        public void PlacedNamesEachRoomAndEachDoor()
        {
            RoomPlan plan = RoomRules.Plan(ThreeBedrooms);

            string placed = RoomRules.Placed(Facts(plan, plan.Cells.Select(cell => new CheckedRoomCell(cell, false, null)).ToList()));

            Assert.Contains("3 rooms", placed);
            Assert.Contains("35 walls", placed);
            Assert.Contains("3 doors", placed);
            Assert.Contains("(19,21)", placed);
            Assert.Contains("(21,23)", placed);
            Assert.Contains("(20,20)", placed);
            Assert.Contains("220 wood", placed);
        }

        [Fact]
        public void AToolCallAndTheHotkeyLineMakeTheSameRow()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("build_room_row", @"{""x"":10,""z"":20,""count"":3,""width"":3,""depth"":3,""doors"":""south""}"), ToolSets.Overseer, out ColonistAction? made, out string error), error);
            Assert.True(ActionText.TryParse("build_room_row 10 20 3 3 3 south", out ColonistAction? parsed, out string lineError), lineError);

            Assert.Equal(ThreeBedrooms, made);
            Assert.Equal(ThreeBedrooms, parsed);
        }

        [Fact]
        public void TheLineOfARowWithAMaterialParsesBack()
        {
            PlaceRoomRow row = ThreeBedrooms with { Material = "granite blocks" };

            Assert.True(ActionText.TryParse(row.Line, out ColonistAction? again, out string error), error);
            Assert.Equal(row, again);
        }

        [Fact]
        public void ARowNeedsADoorSide()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("build_room_row", @"{""x"":10,""z"":20,""count"":3,""width"":3,""depth"":3,""doors"":""up""}"), ToolSets.Overseer, out _, out string error));
            Assert.Contains("doors", error);
        }
    }
}
