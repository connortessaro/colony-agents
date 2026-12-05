using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class LayFloorToolTests
    {
        private static readonly CellSpan RoomInside = new CellSpan(11, 21, 13, 23);

        private static FloorFacts Facts(FloorCells cells, int woodNeeded = 27, int woodOnMap = 300) => new FloorFacts(
            "wood floor", RoomInside, WholeRoom: true, cells,
            NobodyCanConstruct: false, NobodyHasConstructionOn: false, SkillNeeded: 0, BestSkillLevel: 5,
            Materials: new[] { new MaterialCount("wood", woodNeeded, woodOnMap) });

        private static FloorCells Usable(int usable) => new FloorCells(usable, AlreadyLaid: 0, OutsideMap: 0, Unexplored: 0, Blocked: 0, FirstBlocked: null);

        private static LayFloor Parsed(string line)
        {
            bool ok = ActionText.TryParse(line, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return Assert.IsType<LayFloor>(action);
        }

        [Fact]
        public void AToolCallFloorsTheRoomAtACellOrARectangle()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("lay_floor", @"{""what"":""wood floor"",""x"":12,""z"":22}"), ToolSets.Overseer, out ColonistAction? room, out string error), error);
            Assert.True(ToolCallAction.TryMake(new ToolCall("lay_floor", @"{""what"":""wood floor"",""x"":11,""z"":21,""x2"":13,""z2"":23}"), ToolSets.Overseer, out ColonistAction? rectangle, out error), error);

            Assert.Equal(new LayFloor("wood floor", 12, 22), room);
            Assert.Equal(new LayFloor("wood floor", 11, 21, 13, 23), rectangle);
        }

        [Fact]
        public void HalfARectangleIsWrongArguments()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("lay_floor", @"{""what"":""wood floor"",""x"":11,""z"":21,""x2"":13}"), ToolSets.Overseer, out _, out string error));
            Assert.Contains("z2", error);
        }

        [Fact]
        public void TheHotkeyLineReadsALabelOfSeveralWordsThenTwoOrFourNumbers()
        {
            Assert.Equal(new LayFloor("wood floor", 12, 22), Parsed("lay_floor wood floor 12 22"));
            Assert.Equal(new LayFloor("granite tile", 11, 21, 13, 23), Parsed("lay_floor granite tile 11 21 13 23"));
            Assert.False(ActionText.TryParse("lay_floor wood floor 11 21 13", out _, out _));
        }

        [Fact]
        public void TheLineOfAnOrderParsesBackToTheSameOrder()
        {
            foreach (LayFloor order in new[] { new LayFloor("wood floor", 12, 22), new LayFloor("straw matting", 11, 21, 13, 23) })
                Assert.Equal(order, Parsed(order.Line));
        }

        [Fact]
        public void ARectangleLargerThanTheLimitIsRefusedWithTheLimit()
        {
            string? refusal = FloorRules.TooBig(new LayFloor("wood floor", 0, 0, 20, 20));

            Assert.NotNull(refusal);
            Assert.Contains(FloorRules.MostCells.ToString(), refusal);
            Assert.Contains("441", refusal);
            Assert.Null(FloorRules.TooBig(new LayFloor("wood floor", 14, 14, 0, 0)));
            Assert.Null(FloorRules.TooBig(new LayFloor("wood floor", 3, 3)));
        }

        [Fact]
        public void ACellOutsideAClosedRoomIsRefusedNamingTheCellAndTheRectangle()
        {
            string refusal = FloorRules.NotInARoom(40, 41);

            Assert.Contains("(40,41)", refusal);
            Assert.Contains("x2", refusal);
        }

        [Fact]
        public void LaidNamesTheCellsTheFloorTheAreaAndTheCost()
        {
            string laid = FloorRules.Laid(Facts(Usable(9)));

            Assert.Contains("9", laid);
            Assert.Contains("wood floor", laid);
            Assert.Contains("(11,21)", laid);
            Assert.Contains("(13,23)", laid);
            Assert.Contains("27 wood", laid);
        }

        [Fact]
        public void LaidCountsTheCellsLeftOutByCause()
        {
            var cells = new FloorCells(Usable: 6, AlreadyLaid: 2, OutsideMap: 0, Unexplored: 0, Blocked: 1, FirstBlocked: new BlockedCell(12, 23, "Terrain cannot support wood floor."));

            string laid = FloorRules.Laid(Facts(cells));

            Assert.Contains("6", laid);
            Assert.Contains("already", laid);
            Assert.Contains("2", laid);
            Assert.Contains("(12,23)", laid);
            Assert.Contains("terrain cannot support", laid);
        }

        [Fact]
        public void PlacedSaysHowToTurnConstructionOnWhenNobodyHasIt()
        {
            Assert.Contains("set_work", FloorRules.Laid(Facts(Usable(9)) with { NobodyHasConstructionOn = true }));
            Assert.DoesNotContain("set_work", FloorRules.Laid(Facts(Usable(9))));
        }

        [Fact]
        public void NoCellThatCanTakeTheFloorIsRefusedWithTheCauses()
        {
            var cells = new FloorCells(Usable: 0, AlreadyLaid: 0, OutsideMap: 4, Unexplored: 0, Blocked: 5, FirstBlocked: new BlockedCell(12, 22, "Space already occupied."));

            string? refusal = FloorRules.Refusal(Facts(cells));

            Assert.NotNull(refusal);
            Assert.Contains("9", refusal);
            Assert.Contains("outside the map", refusal);
            Assert.Contains("(12,22)", refusal);
        }

        [Fact]
        public void AFloorThatAlreadyCoversEveryCellIsNotRefusedAndSaysSo()
        {
            var cells = new FloorCells(Usable: 0, AlreadyLaid: 9, OutsideMap: 0, Unexplored: 0, Blocked: 0, FirstBlocked: null);

            Assert.Null(FloorRules.Refusal(Facts(cells, woodNeeded: 0, woodOnMap: 0) with { NobodyCanConstruct = true }));
            Assert.Contains("already", FloorRules.Laid(Facts(cells, woodNeeded: 0)));
        }

        [Fact]
        public void MissingMaterialIsRefusedWithWhatIsNeededAndWhatIsThere()
        {
            string? refusal = FloorRules.Refusal(Facts(Usable(9), woodNeeded: 27, woodOnMap: 10));

            Assert.NotNull(refusal);
            Assert.Contains("27 wood", refusal);
            Assert.Contains("10 wood", refusal);
            Assert.Null(FloorRules.Refusal(Facts(Usable(9), woodNeeded: 27, woodOnMap: 27)));
        }

        [Fact]
        public void NobodyToBuildOrTooLowASkillIsRefused()
        {
            string? nobody = FloorRules.Refusal(Facts(Usable(9)) with { NobodyCanConstruct = true });
            string? skill = FloorRules.Refusal(Facts(Usable(9)) with { SkillNeeded = 6, BestSkillLevel = 3 });

            Assert.NotNull(nobody);
            Assert.Contains("Construction", nobody);
            Assert.NotNull(skill);
            Assert.Contains("6", skill);
            Assert.Contains("3", skill);
        }

        [Fact]
        public void TheOverseerIsToldToPlanRoomsAndFloorThem()
        {
            Assert.Contains("build_room_row", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("lay_floor", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("kitchen", OverseerText.SystemFor(ToolSets.Overseer));
        }

        [Fact]
        public void AFloorThatNeedsResearchIsRefusedWithTheProject()
        {
            var floors = new[]
            {
                new BuildableName("wood floor", null),
                new BuildableName("granite tile", new BuildLock(new[] { "stonecutting" }, Array.Empty<string>())),
            };

            BuildingPick locked = BuildCatalog.PickBuilding("granite tile", floors, "floor");
            BuildingPick unknown = BuildCatalog.PickBuilding("marble floor", floors, "floor");

            Assert.Contains("stonecutting", Assert.IsType<BuildingRefused>(locked).Reason);
            Assert.Contains("wood floor", Assert.IsType<BuildingRefused>(unknown).Reason);
        }
    }
}
