using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class DoorRulesTests
    {
        private static readonly MapCell BedroomDoor = new MapCell(112, 112);
        private static readonly Func<MapCell, bool> BedroomWallsBesideTheDoor = Among((111, 112), (113, 112));
        private static readonly IReadOnlyList<MapCell> NoCells = Array.Empty<MapCell>();

        private static Func<MapCell, bool> Among(params (int X, int Z)[] cells)
        {
            HashSet<MapCell> set = cells.Select(cell => new MapCell(cell.X, cell.Z)).ToHashSet();
            return set.Contains;
        }

        private static IReadOnlyList<MapCell> WallRow(int fromX, int toX, int z) =>
            Enumerable.Range(fromX, toX - fromX + 1).Select(x => new MapCell(x, z)).ToList();

        [Fact]
        public void AWallRightInFrontOfADoorBlocksItAndIsNamed()
        {
            BlockedDoor? blocked = DoorRules.FirstBlocked(WallRow(110, 114, z: 111), NoCells, Among((112, 112)), BedroomWallsBesideTheDoor);

            Assert.NotNull(blocked);
            Assert.Equal(BedroomDoor, blocked!.Door);
            Assert.Equal(new[] { new MapCell(112, 111) }, blocked.InTheWay);
        }

        [Fact]
        public void AWallThatStopsShortOfTheDoorLeavesItOpen()
        {
            BlockedDoor? blocked = DoorRules.FirstBlocked(WallRow(114, 118, z: 111), NoCells, Among((120, 112)), Among((119, 112), (121, 112)));

            Assert.Null(blocked);
        }

        [Fact]
        public void ADoorThatWasAlreadyBlockedIsNotBlamedOnTheNewWall()
        {
            Func<MapCell, bool> alreadyWalledOff = Among((111, 112), (113, 112), (112, 111));

            BlockedDoor? blocked = DoorRules.FirstBlocked(new[] { new MapCell(112, 113) }, NoCells, Among((112, 112)), alreadyWalledOff);

            Assert.Null(blocked);
        }

        [Fact]
        public void ANewDoorThatOpensOntoAWallIsBlocked()
        {
            BlockedDoor? blocked = DoorRules.FirstBlocked(
                new[] { new MapCell(11, 20), new MapCell(13, 20) }, new[] { new MapCell(12, 20) }, Among(), Among((12, 19)));

            Assert.NotNull(blocked);
            Assert.Equal(new MapCell(12, 20), blocked!.Door);
            Assert.Equal(new[] { new MapCell(12, 19) }, blocked.InTheWay);
        }

        [Fact]
        public void ANewDoorWithOpenGroundOnBothSidesIsFine()
        {
            BlockedDoor? blocked = DoorRules.FirstBlocked(
                new[] { new MapCell(11, 20), new MapCell(13, 20) }, new[] { new MapCell(12, 20) }, Among(), Among());

            Assert.Null(blocked);
        }

        [Fact]
        public void TheRefusalNamesTheDoorAndTheCellInTheWay()
        {
            string refusal = DoorRules.Refusal(new BlockedDoor(BedroomDoor, new[] { new MapCell(112, 111) }));

            Assert.Contains("(112,112)", refusal);
            Assert.Contains("(112,111)", refusal);
        }
    }
}
