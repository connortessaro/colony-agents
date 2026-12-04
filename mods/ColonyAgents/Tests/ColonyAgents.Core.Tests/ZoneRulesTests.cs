using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ZoneRulesTests
    {
        private static readonly ZoneCells NoneLeftOut = new ZoneCells(Usable: 12, OutsideMap: 0, NotSeen: 0, InAZone: 0, Blocked: 0, PoorSoil: 0);

        private static ZoneFacts Growing(ZoneCells cells) => new ZoneFacts(ZoneKind.Growing, 1, 2, 4, 4, cells, NobodyCanGrow: false, PlantLabel: "potato plant");

        [Fact]
        public void CornersAreSortedSoAnyTwoOppositeCornersWork()
        {
            Assert.Equal(new PlaceZone(ZoneKind.Stockpile, 1, 2, 4, 6), ZoneRules.Sorted(new PlaceZone(ZoneKind.Stockpile, 4, 6, 1, 2)));
            Assert.Equal(new PlaceZone(ZoneKind.Stockpile, 1, 2, 4, 6), ZoneRules.Sorted(new PlaceZone(ZoneKind.Stockpile, 1, 6, 4, 2)));
        }

        [Fact]
        public void AZoneOverTheCellLimitIsRefused()
        {
            Assert.Null(ZoneRules.TooBig(new PlaceZone(ZoneKind.Growing, 0, 0, 11, 11)));
            Assert.Equal("a zone can cover at most 144 cells, and (0,0) to (12,11) is 156",
                ZoneRules.TooBig(new PlaceZone(ZoneKind.Growing, 12, 11, 0, 0)));
        }

        [Fact]
        public void AZoneWiderThanTheNumberRangeIsRefusedNotWrappedToSmall()
        {
            Assert.Equal("a zone can cover at most 144 cells, and (0,0) to (2147483647,0) is 2147483648",
                ZoneRules.TooBig(new PlaceZone(ZoneKind.Stockpile, 0, 0, int.MaxValue, 0)));
            Assert.Equal("a zone can cover at most 144 cells, and (-2147483648,0) to (2147483647,0) is 4294967296",
                ZoneRules.TooBig(new PlaceZone(ZoneKind.Stockpile, int.MinValue, 0, int.MaxValue, 0)));
            Assert.Equal("a zone can cover at most 144 cells, and (-1000000000,0) to (1200000000,0) is 2200000001",
                ZoneRules.TooBig(new PlaceZone(ZoneKind.Stockpile, -1000000000, 0, 1200000000, 0)));
            Assert.Equal("a zone can cover at most 144 cells, and (-2147483648,-2147483648) to (2147483647,2147483647) is 18446744073709551616",
                ZoneRules.TooBig(new PlaceZone(ZoneKind.Stockpile, int.MinValue, int.MinValue, int.MaxValue, int.MaxValue)));
        }

        [Fact]
        public void ZoneWordsAreReadInAnyCase()
        {
            Assert.True(ZoneRules.TryReadKind("Stockpile", out ZoneKind stockpile));
            Assert.Equal(ZoneKind.Stockpile, stockpile);
            Assert.True(ZoneRules.TryReadKind("growing", out ZoneKind growing));
            Assert.Equal(ZoneKind.Growing, growing);
            Assert.False(ZoneRules.TryReadKind("dump", out _));
            Assert.Equal("growing", ZoneRules.Word(ZoneKind.Growing));
        }

        [Fact]
        public void NoUsableCellIsRefusedWithEachReasonCounted()
        {
            var cells = new ZoneCells(Usable: 0, OutsideMap: 0, NotSeen: 1, InAZone: 8, Blocked: 0, PoorSoil: 3);
            Assert.Equal("none of the 12 cells from (1,2) to (4,4) can be a growing zone (not seen yet: 1, already in a zone: 8, soil too poor to grow in: 3)",
                ZoneRules.Refusal(Growing(cells)));
        }

        [Fact]
        public void AColonyWhereNobodyCanGrowIsRefusedAGrowingZone()
        {
            Assert.Equal("nobody in the colony can do Growing work, so nobody would sow a growing zone",
                ZoneRules.Refusal(Growing(NoneLeftOut) with { NobodyCanGrow = true }));
            Assert.Null(ZoneRules.Refusal(Growing(NoneLeftOut) with { Kind = ZoneKind.Stockpile, NobodyCanGrow = true }));
        }

        [Fact]
        public void SomeUsableCellsAreEnough()
        {
            Assert.Null(ZoneRules.Refusal(Growing(NoneLeftOut with { Usable = 1, Blocked = 11 })));
        }

        [Fact]
        public void MadeSaysTheSizeWhatHappensNextAndWhatWasLeftOut()
        {
            Assert.Equal("made a growing zone of 12 cells from (1,2) to (4,4) for potato plant; colonists sow it as Growing work",
                ZoneRules.Made(Growing(NoneLeftOut)));
            var someOut = new ZoneCells(Usable: 9, OutsideMap: 1, NotSeen: 0, InAZone: 0, Blocked: 2, PoorSoil: 0);
            Assert.Equal("made a stockpile zone of 9 cells from (1,2) to (4,4); colonists haul items there; left out 3 cells (outside the map: 1, blocked by buildings, water or the map edge: 2)",
                ZoneRules.Made(Growing(someOut) with { Kind = ZoneKind.Stockpile }));
        }
    }
}
