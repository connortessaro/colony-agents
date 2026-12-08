using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record RouteAsk(
        IReadOnlySet<(int X, int Z)> Starts,
        IReadOnlySet<(int X, int Z)> Ends,
        IReadOnlySet<(int X, int Z)> Carrying,
        Func<(int X, int Z), bool> CanLay);

    public abstract record PowerRoute;

    public sealed record RouteFound(IReadOnlyList<(int X, int Z)> NewConduits) : PowerRoute;

    public sealed record NoRoute : PowerRoute;

    public sealed record RouteTooLong : PowerRoute;

    public static class ConduitRoutes
    {
        public const int MostConduits = 100;
        public const int ReachCells = 6;
        private const int CostOfOneConduit = 1000;
        private const int CostOfOneBend = 1;
        private const int NoDirection = 4;
        private static readonly (int X, int Z)[] Steps = { (1, 0), (0, 1), (-1, 0), (0, -1) };

        public static IReadOnlySet<(int X, int Z)> WithinReach(int x, int z)
        {
            var cells = new HashSet<(int X, int Z)>();
            for (int dx = -ReachCells; dx <= ReachCells; dx++)
                for (int dz = -ReachCells; dz <= ReachCells; dz++)
                    cells.Add((x + dx, z + dz));
            return cells;
        }

        public static PowerRoute Find(RouteAsk ask)
        {
            var canLay = new Dictionary<(int X, int Z), bool>();
            bool CanEnter((int X, int Z) cell)
            {
                if (ask.Carrying.Contains(cell) || ask.Starts.Contains(cell))
                    return true;
                if (!canLay.TryGetValue(cell, out bool layable))
                {
                    layable = ask.CanLay(cell);
                    canLay[cell] = layable;
                }
                return layable;
            }
            bool NeedsConduit((int X, int Z) cell) => !ask.Carrying.Contains(cell) && !ask.Starts.Contains(cell);

            var bestCost = new Dictionary<(int X, int Z, int Direction), int>();
            var cameFrom = new Dictionary<(int X, int Z, int Direction), (int X, int Z, int Direction)>();
            var queue = new PriorityQueue<(int X, int Z, int Direction), int>();
            foreach ((int X, int Z) start in ask.Starts.OrderBy(cell => cell.X).ThenBy(cell => cell.Z))
            {
                var state = (start.X, start.Z, NoDirection);
                bestCost[state] = 0;
                queue.Enqueue(state, 0);
            }

            bool cutAtTheLimit = false;
            while (queue.TryDequeue(out (int X, int Z, int Direction) state, out int cost))
            {
                if (cost > bestCost[state])
                    continue;
                if (ask.Ends.Contains((state.X, state.Z)))
                    return new RouteFound(CellsBack(state, cameFrom).Where(NeedsConduit).ToList());
                for (int direction = 0; direction < Steps.Length; direction++)
                {
                    (int X, int Z) next = (state.X + Steps[direction].X, state.Z + Steps[direction].Z);
                    if (!CanEnter(next))
                        continue;
                    int nextCost = cost
                        + (NeedsConduit(next) ? CostOfOneConduit : 0)
                        + (state.Direction != NoDirection && state.Direction != direction ? CostOfOneBend : 0);
                    if (nextCost / CostOfOneConduit > MostConduits)
                    {
                        cutAtTheLimit = true;
                        continue;
                    }
                    var nextState = (next.X, next.Z, direction);
                    if (bestCost.TryGetValue(nextState, out int known) && known <= nextCost)
                        continue;
                    bestCost[nextState] = nextCost;
                    cameFrom[nextState] = state;
                    queue.Enqueue(nextState, nextCost);
                }
            }
            return cutAtTheLimit ? new RouteTooLong() : new NoRoute();
        }

        private static List<(int X, int Z)> CellsBack((int X, int Z, int Direction) end, Dictionary<(int X, int Z, int Direction), (int X, int Z, int Direction)> cameFrom)
        {
            var cells = new List<(int X, int Z)>();
            var state = end;
            cells.Add((state.X, state.Z));
            while (cameFrom.TryGetValue(state, out var previous))
            {
                state = previous;
                cells.Add((state.X, state.Z));
            }
            cells.Reverse();
            return cells;
        }
    }
}
