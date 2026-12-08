using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class BuildPenToolTests
    {
        private static readonly PlacePen FiveByFour = new PlacePen(10, 20, 5, 4);

        private static PenFacts Facts(PlacePen pen, Func<PenCell, CheckedPenCell>? check = null)
        {
            PenPlan plan = PenRules.Plan(pen);
            return new PenFacts(
                plan.Inside,
                plan.Cells.Select(check ?? (cell => new CheckedPenCell(cell, AlreadyStands: false, Refusal: null))).ToList(),
                plan.MarkerX,
                plan.MarkerZ,
                MarkerStands: false,
                MarkerRefusal: null,
                NobodyCanConstruct: false,
                NobodyHasConstructionOn: false,
                Materials: new[] { new MaterialCount("wood", 75, 200) });
        }

        [Fact]
        public void AToolCallPlacesAPenWithAnOptionalGateAndMaterial()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("build_pen", @"{""x"":10,""z"":20,""width"":5,""depth"":4,""gate"":""east 2"",""material"":""wood""}"), ToolSets.Overseer, out ColonistAction? action, out _));
            Assert.Equal(new PlacePen(10, 20, 5, 4) { Gate = new RoomDoor(Facing.East, 2), Material = "wood" }, action);
            Assert.True(ToolCallAction.TryMake(new ToolCall("build_pen", @"{""x"":10,""z"":20,""width"":5,""depth"":4}"), ToolSets.Overseer, out ColonistAction? plain, out _));
            Assert.Equal(FiveByFour, plain);
            Assert.False(ToolCallAction.TryMake(new ToolCall("build_pen", @"{""x"":10,""z"":20,""width"":5,""depth"":4,""gate"":""east north""}"), ToolSets.Overseer, out _, out _));
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameOrder()
        {
            Assert.True(ActionText.TryParse("build_pen 10 20 5 4 east 2 wood", out ColonistAction? action, out _));
            Assert.Equal(new PlacePen(10, 20, 5, 4) { Gate = new RoomDoor(Facing.East, 2), Material = "wood" }, action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
            Assert.True(ActionText.TryParse("build_pen 10 20 5 4", out ColonistAction? plain, out _));
            Assert.Equal(FiveByFour, plain);
        }

        [Fact]
        public void APenIsAClosedRingOfFenceWithOneGateAndAMarkerInside()
        {
            PenPlan plan = PenRules.Plan(FiveByFour with { Gate = new RoomDoor(Facing.East, 2) });

            Assert.Equal(2 * 7 + 2 * 4, plan.Cells.Count);
            Assert.Equal(plan.Cells.Count, plan.Cells.Select(cell => (cell.X, cell.Z)).Distinct().Count());
            Assert.All(plan.Cells, cell => Assert.True(cell.X == 10 || cell.X == 16 || cell.Z == 20 || cell.Z == 25));
            PenCell gate = Assert.Single(plan.Cells, cell => cell.What == PenPiece.Gate);
            Assert.Equal((16, 22), (gate.X, gate.Z));
            Assert.Equal(new CellSpan(11, 21, 15, 24), plan.Inside);
            Assert.InRange(plan.MarkerX, 11, 15);
            Assert.InRange(plan.MarkerZ, 21, 24);
        }

        [Fact]
        public void WithoutAGateTheGateSitsInTheMiddleOfTheSouthFence()
        {
            PenCell gate = Assert.Single(PenRules.Plan(FiveByFour).Cells, cell => cell.What == PenPiece.Gate);

            Assert.Equal((13, 20), (gate.X, gate.Z));
        }

        [Fact]
        public void APenTooSmallOrTooLargeOrWithAGateOffItsFenceIsRefused()
        {
            Assert.Contains("2", PenRules.ShapeRefusal(new PlacePen(10, 20, 2, 4)));
            Assert.Contains((PenRules.LargestInnerSide + 1).ToString(), PenRules.ShapeRefusal(new PlacePen(10, 20, 5, PenRules.LargestInnerSide + 1)));
            Assert.Contains("9", PenRules.ShapeRefusal(FiveByFour with { Gate = new RoomDoor(Facing.North, 9) }));
            Assert.Null(PenRules.ShapeRefusal(FiveByFour));
        }

        [Fact]
        public void ABlockedCellIsRefusedNamingTheCellAndTheGameReason()
        {
            PenFacts facts = Facts(FiveByFour, cell => new CheckedPenCell(cell, false, cell.X == 10 && cell.Z == 21 ? "Space already occupied." : null));

            string refusal = PenRules.Refusal(facts)!;

            Assert.Contains("(10,21)", refusal);
            Assert.Contains("occupied", refusal);
        }

        [Fact]
        public void MissingMaterialsOrNoBuildersAreRefused()
        {
            PenFacts poor = Facts(FiveByFour) with { Materials = new[] { new MaterialCount("wood", 75, 20) } };
            PenFacts nobody = Facts(FiveByFour) with { NobodyCanConstruct = true };
            PenFacts markerBlocked = Facts(FiveByFour) with { MarkerRefusal = "Space already occupied." };

            Assert.Contains("75", PenRules.Refusal(poor));
            Assert.Contains("20", PenRules.Refusal(poor));
            Assert.Contains("Construction", PenRules.Refusal(nobody));
            Assert.Contains("marker", PenRules.Refusal(markerBlocked));
            Assert.Null(PenRules.Refusal(Facts(FiveByFour)));
        }

        [Fact]
        public void ThePlacedPenNamesItsGateMarkerInnerCellsAndMaterials()
        {
            PenFacts facts = Facts(FiveByFour);

            string placed = PenRules.Placed(facts);

            Assert.Contains("(13,20)", placed);
            Assert.Contains("(" + facts.MarkerX + "," + facts.MarkerZ + ")", placed);
            Assert.Contains("(11,21)", placed);
            Assert.Contains("(15,24)", placed);
            Assert.Contains("20", placed);
            Assert.Contains("75 wood", placed);
        }

        [Fact]
        public void FenceThatAlreadyStandsIsKeptAndOnlyTheRestIsPlaced()
        {
            PenFacts facts = Facts(FiveByFour, cell => new CheckedPenCell(cell, AlreadyStands: cell.X == 10, Refusal: null));

            IReadOnlyList<PenCell> toPlace = PenRules.ToPlace(facts.Cells);

            Assert.Equal(facts.Cells.Count - 6, toPlace.Count);
            Assert.DoesNotContain(toPlace, cell => cell.X == 10);
        }
    }
}
