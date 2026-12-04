using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ConduitRouteTests
    {
        private static readonly HashSet<(int X, int Z)> NoCells = new HashSet<(int X, int Z)>();

        private static RouteAsk Ask(
            IEnumerable<(int X, int Z)> starts,
            IEnumerable<(int X, int Z)> ends,
            IEnumerable<(int X, int Z)>? carrying = null,
            IEnumerable<(int X, int Z)>? blocked = null)
        {
            HashSet<(int X, int Z)> blockedCells = blocked?.ToHashSet() ?? NoCells;
            return new RouteAsk(
                starts.ToHashSet(),
                ends.ToHashSet(),
                carrying?.ToHashSet() ?? NoCells,
                cell => cell.X >= 0 && cell.Z >= 0 && cell.X < 40 && cell.Z < 40 && !blockedCells.Contains(cell));
        }

        private static int Bends(IReadOnlyList<(int X, int Z)> cells)
        {
            int bends = 0;
            for (int index = 2; index < cells.Count; index++)
            {
                bool firstAlongX = cells[index - 1].Z == cells[index - 2].Z;
                bool secondAlongX = cells[index].Z == cells[index - 1].Z;
                if (firstAlongX != secondAlongX)
                    bends++;
            }
            return bends;
        }

        private static bool EachStepIsOneCellSideways(IReadOnlyList<(int X, int Z)> cells)
        {
            for (int index = 1; index < cells.Count; index++)
            {
                int step = System.Math.Abs(cells[index].X - cells[index - 1].X) + System.Math.Abs(cells[index].Z - cells[index - 1].Z);
                if (step != 1)
                    return false;
            }
            return true;
        }

        [Fact]
        public void AStraightRunLaysOneConduitOnEachCellBetweenTheNetAndTheEnd()
        {
            PowerRoute route = ConduitRoutes.Find(Ask(new[] { (2, 5) }, new[] { (8, 5) }));

            RouteFound found = Assert.IsType<RouteFound>(route);
            Assert.Equal(new[] { (3, 5), (4, 5), (5, 5), (6, 5), (7, 5), (8, 5) }, found.NewConduits);
        }

        [Fact]
        public void ARunAcrossBothAxesTurnsOnlyOnce()
        {
            RouteFound found = Assert.IsType<RouteFound>(ConduitRoutes.Find(Ask(new[] { (2, 2) }, new[] { (12, 9) })));

            Assert.Equal(17, found.NewConduits.Count);
            Assert.True(EachStepIsOneCellSideways(new[] { (2, 2) }.Concat(found.NewConduits).ToList()));
            Assert.Equal(1, Bends(found.NewConduits));
        }

        [Fact]
        public void AWallInTheWayIsWalkedAroundOnTheShortestWay()
        {
            var wall = Enumerable.Range(0, 8).Select(z => (6, z)).ToList();

            RouteFound found = Assert.IsType<RouteFound>(ConduitRoutes.Find(Ask(new[] { (2, 2) }, new[] { (10, 2) }, blocked: wall)));

            Assert.DoesNotContain(found.NewConduits, cell => wall.Contains(cell));
            Assert.Equal(8 + 2 * 6, found.NewConduits.Count);
            Assert.True(EachStepIsOneCellSideways(new[] { (2, 2) }.Concat(found.NewConduits).ToList()));
        }

        [Fact]
        public void CellsThatAlreadyCarryPowerGetNoNewConduit()
        {
            var existing = new[] { (4, 5), (5, 5), (6, 5) };

            RouteFound found = Assert.IsType<RouteFound>(ConduitRoutes.Find(Ask(new[] { (2, 5) }, new[] { (8, 5) }, carrying: existing)));

            Assert.Equal(new[] { (3, 5), (7, 5), (8, 5) }, found.NewConduits);
        }

        [Fact]
        public void AnEndThePowerNetAlreadyReachesNeedsNoConduit()
        {
            RouteFound found = Assert.IsType<RouteFound>(ConduitRoutes.Find(Ask(new[] { (2, 5), (3, 5) }, new[] { (3, 5), (9, 9) })));

            Assert.Empty(found.NewConduits);
        }

        [Fact]
        public void TheNearestOfSeveralStartsIsUsed()
        {
            RouteFound found = Assert.IsType<RouteFound>(ConduitRoutes.Find(Ask(new[] { (0, 0), (20, 5) }, new[] { (25, 5) })));

            Assert.Equal(5, found.NewConduits.Count);
        }

        [Fact]
        public void AnEndWalledOffOnEverySideHasNoRoute()
        {
            var ring = new[] { (9, 5), (11, 5), (10, 4), (10, 6) };

            Assert.IsType<NoRoute>(ConduitRoutes.Find(Ask(new[] { (2, 5) }, new[] { (10, 5) }, blocked: ring)));
        }

        [Fact]
        public void ARouteLongerThanTheLimitIsTooLong()
        {
            var atTheLimit = new RouteAsk(
                new HashSet<(int X, int Z)> { (0, 0) },
                new HashSet<(int X, int Z)> { (ConduitRoutes.MostConduits, 0) },
                NoCells,
                cell => cell.X >= 0 && cell.Z >= 0 && cell.X < 300 && cell.Z < 300);
            var pastTheLimit = atTheLimit with { Ends = new HashSet<(int X, int Z)> { (ConduitRoutes.MostConduits + 1, 0) } };

            Assert.Equal(ConduitRoutes.MostConduits, Assert.IsType<RouteFound>(ConduitRoutes.Find(atTheLimit)).NewConduits.Count);
            Assert.IsType<RouteTooLong>(ConduitRoutes.Find(pastTheLimit));
        }

        [Fact]
        public void ABuildingConnectsToConduitWithinSixCellsSoTheRouteStopsThere()
        {
            IReadOnlySet<(int X, int Z)> reach = ConduitRoutes.WithinReach(20, 5);

            RouteFound found = Assert.IsType<RouteFound>(ConduitRoutes.Find(Ask(new[] { (0, 5) }, reach)));

            Assert.Equal(20 - ConduitRoutes.ReachCells, found.NewConduits.Count);
            Assert.Equal((20 - ConduitRoutes.ReachCells, 5), found.NewConduits[^1]);
        }
    }
}
