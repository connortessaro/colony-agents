using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ZoneChangesTests
    {
        private static List<ZoneCell> Rectangle(int fromX, int fromZ, int toX, int toZ)
        {
            var cells = new List<ZoneCell>();
            for (int x = fromX; x <= toX; x++)
                for (int z = fromZ; z <= toZ; z++)
                    cells.Add(new ZoneCell(x, z));
            return cells;
        }

        [Fact]
        public void ShrinkingRemovesTheZoneCellsInsideTheRectangleWithCornersInAnyOrder()
        {
            List<ZoneCell> zone = Rectangle(10, 10, 15, 13);

            CellsToRemove plan = Assert.IsType<CellsToRemove>(ZoneRules.Shrink(new ShrinkZone("Stockpile zone 1", 15, 13, 14, 0), zone));

            Assert.Equal(Rectangle(14, 10, 15, 13).OrderBy(cell => cell.X).ThenBy(cell => cell.Z), plan.Cells.OrderBy(cell => cell.X).ThenBy(cell => cell.Z));
            Assert.Contains("Stockpile zone 1", plan.Done);
            Assert.Contains("8", plan.Done);
            Assert.Contains("16", plan.Done);
        }

        [Fact]
        public void ShrinkingAwayEveryCellSaysTheZoneIsGone()
        {
            CellsToRemove plan = Assert.IsType<CellsToRemove>(ZoneRules.Shrink(new ShrinkZone("Stockpile zone 1", 0, 0, 100, 100), Rectangle(10, 10, 11, 11)));

            Assert.Equal(4, plan.Cells.Count);
            Assert.Contains("gone", plan.Done);
        }

        [Fact]
        public void ARectangleMissingTheZoneIsRefusedWithWhereTheZoneLies()
        {
            ShrinkRefused refused = Assert.IsType<ShrinkRefused>(ZoneRules.Shrink(new ShrinkZone("Stockpile zone 1", 0, 0, 5, 5), Rectangle(10, 10, 15, 13)));

            Assert.Contains("Stockpile zone 1", refused.Reason);
            Assert.Contains("(10,10)", refused.Reason);
            Assert.Contains("(15,13)", refused.Reason);
        }

        [Fact]
        public void AHugeRectangleDoesNotOverflow()
        {
            CellsToRemove plan = Assert.IsType<CellsToRemove>(ZoneRules.Shrink(new ShrinkZone("Stockpile zone 1", int.MinValue, int.MinValue, int.MaxValue, int.MaxValue), Rectangle(1, 1, 2, 2)));

            Assert.Equal(4, plan.Cells.Count);
        }

        [Fact]
        public void DeletingNamesTheZoneAndItsCells()
        {
            string done = ZoneRules.Deleted("Growing zone 1", 36);

            Assert.Contains("Growing zone 1", done);
            Assert.Contains("36", done);
        }
    }
}
