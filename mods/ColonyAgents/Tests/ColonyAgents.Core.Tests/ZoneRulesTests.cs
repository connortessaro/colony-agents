using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ZoneRulesTests
    {
        private static readonly PlaceZone Farm = new PlaceZone(ZoneKind.Growing, 100, 120, 105, 125);

        private static ColonistAction Made(string arguments)
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("place_zone", arguments), ToolSets.Pawn, out ColonistAction? action, out string error), error);
            return action!;
        }

        private static string ErrorFor(string arguments)
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("place_zone", arguments), ToolSets.Pawn, out _, out string error));
            return error;
        }

        private static ZoneCells Cells(int usable = 0, int outsideMap = 0, int notSeen = 0, int inAZone = 0, int blocked = 0, int poorSoil = 0)
        {
            return new ZoneCells(usable, outsideMap, notSeen, inAZone, blocked, poorSoil);
        }

        [Fact]
        public void TheZoneKeepsTheLargestPieceOfUsableCellsEvenWhenASmallerOneHoldsTheLowestCorner()
        {
            var lone = new MapCell(100, 120);
            MapCell[] block = { new MapCell(102, 122), new MapCell(103, 122), new MapCell(102, 123), new MapCell(103, 123) };

            Assert.Equal(block, ZoneRules.LargestPiece(new[] { lone }.Concat(block).ToList()));
        }

        [Fact]
        public void CellsThatMeetOnlyAtACornerArePiecesOfTheirOwn()
        {
            MapCell[] cells = { new MapCell(100, 120), new MapCell(101, 121), new MapCell(102, 121) };

            Assert.Equal(new[] { new MapCell(101, 121), new MapCell(102, 121) }, ZoneRules.LargestPiece(cells));
        }

        [Fact]
        public void AConnectedRectangleStaysWhole()
        {
            MapCell[] rectangle = Enumerable.Range(100, 6).SelectMany(x => Enumerable.Range(120, 6).Select(z => new MapCell(x, z))).ToArray();

            Assert.Equal(rectangle, ZoneRules.LargestPiece(rectangle));
        }

        [Fact]
        public void AToolCallPlacesAZoneOverTheRectangleWhicheverCornersItNames()
        {
            Assert.Equal(Farm, Made(@"{""kind"":""growing"",""x"":100,""z"":120,""x2"":105,""z2"":125}"));
            Assert.Equal(Farm, Made(@"{""kind"":""Growing"",""x"":105,""z"":125,""x2"":100,""z2"":120}"));
            Assert.Equal(new PlaceZone(ZoneKind.Stockpile, 7, 3, 9, 3), Made(@"{""kind"":""stockpile"",""x"":9,""z"":3,""x2"":7,""z2"":3}"));
        }

        [Fact]
        public void AnUnknownKindIsRefusedNamingTheKindsThereAre()
        {
            string error = ErrorFor(@"{""kind"":""dumping"",""x"":1,""z"":1,""x2"":2,""z2"":2}");

            Assert.Contains("stockpile", error);
            Assert.Contains("growing", error);
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameAsTheActionWritesIt()
        {
            Assert.True(ActionText.TryParse(Farm.Line, out ColonistAction? again, out string error), error);
            Assert.Equal(Farm, again);
        }

        [Theory]
        [InlineData(0, 0, 11, 11, true)]
        [InlineData(0, 0, 12, 11, false)]
        [InlineData(0, 0, 143, 0, true)]
        [InlineData(int.MinValue, int.MinValue, int.MaxValue, int.MaxValue, false)]
        public void AZoneCoversAtMostItsCapOfCells(int x, int z, int x2, int z2, bool allowed)
        {
            string? tooBig = ZoneRules.TooBig(PlaceZone.Spanning(ZoneKind.Stockpile, x, z, x2, z2));

            Assert.Equal(allowed, tooBig == null);
            if (!allowed)
                Assert.Contains(ZoneRules.MostCells.ToString(), tooBig);
        }

        [Fact]
        public void ARectangleWithNoUsableCellIsRefusedWithEachCauseCounted()
        {
            string? refusal = ZoneRules.Refusal(new ZoneFacts(Farm, Cells(poorSoil: 30, inAZone: 6), NobodyCanGrow: false));

            Assert.NotNull(refusal);
            Assert.Contains("36", refusal);
            Assert.Contains("soil too poor to grow in: 30", refusal);
            Assert.Contains("already in a zone: 6", refusal);
        }

        [Fact]
        public void AGrowingZoneNobodyCanSowIsRefusedButAStockpileIsNot()
        {
            Assert.Contains("Growing", ZoneRules.Refusal(new ZoneFacts(Farm, Cells(usable: 36), NobodyCanGrow: true)));
            Assert.Null(ZoneRules.Refusal(new ZoneFacts(Farm with { Kind = ZoneKind.Stockpile }, Cells(usable: 36), NobodyCanGrow: true)));
        }

        [Fact]
        public void AMadeZoneNamesItselfItsCellsItsCropAndWhatWasLeftOut()
        {
            string made = ZoneRules.Made(new ZoneFacts(Farm, Cells(usable: 32, blocked: 4), NobodyCanGrow: false), "Growing zone 2", 30, "rice plant");

            Assert.Contains("Growing zone 2", made);
            Assert.Contains("30 cells", made);
            Assert.Contains("rice plant", made);
            Assert.Contains("left out 6", made);
            Assert.Contains("blocked by a building, water or the map edge: 4", made);
            Assert.Contains("cut off from the rest of the zone: 2", made);
        }

        [Fact]
        public void AZoneThatTookEveryCellLeavesNothingOut()
        {
            string made = ZoneRules.Made(new ZoneFacts(Farm with { Kind = ZoneKind.Stockpile }, Cells(usable: 36), NobodyCanGrow: false), "Stockpile zone 3", 36, "");

            Assert.Contains("Stockpile zone 3", made);
            Assert.Contains("36 cells", made);
            Assert.DoesNotContain("left out", made);
        }
    }
}
