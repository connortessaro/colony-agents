using System;
using System.Collections.Generic;

namespace RimMoltGuard
{
    public sealed class MapCell
    {
        public MapCell(int map, int x, int z)
        {
            Map = map;
            X = x;
            Z = z;
        }

        public int Map { get; }
        public int X { get; }
        public int Z { get; }
    }

    public sealed class ColonistView
    {
        public string Id = "";
        public string Name = "";
        public MapCell Position = new MapCell(0, 0, 0);
        public float Health = 1f;
        public bool Downed;
        public bool InMentalState;
    }

    public sealed class GameView
    {
        public int HostileCount;
        public List<ColonistView> Colonists = new List<ColonistView>();
        public List<MapCell> Fires = new List<MapCell>();
    }

    public sealed class WaitStop
    {
        public WaitStop(string cause, ColonistView? colonist)
        {
            Cause = cause;
            Colonist = colonist;
        }

        public string Cause { get; }
        public ColonistView? Colonist { get; }
    }

    public static class StopCauses
    {
        public const string ColonistDowned = "colonistDowned";
        public const string ColonistMentalBreak = "colonistMentalBreak";
        public const string HostileCountIncreased = "hostileCountIncreased";
        public const string ColonistInjured = "colonistInjured";
        public const string FireNearColonists = "fireNearColonists";

        public static readonly string[] All =
        {
            ColonistDowned,
            ColonistMentalBreak,
            HostileCountIncreased,
            ColonistInjured,
            FireNearColonists,
        };
    }

    public static class WaitStopRules
    {
        public const int FireDistanceCells = 10;

        public static WaitStop? Check(GameView start, GameView now, ICollection<string> turnedOff)
        {
            if (!turnedOff.Contains(StopCauses.ColonistDowned))
            {
                ColonistView? downed = FirstChangedColonist(start, now, (before, after) => after.Downed && !before.Downed);
                if (downed != null)
                {
                    return new WaitStop(StopCauses.ColonistDowned, downed);
                }
            }

            if (!turnedOff.Contains(StopCauses.ColonistMentalBreak))
            {
                ColonistView? broken = FirstChangedColonist(start, now, (before, after) => after.InMentalState && !before.InMentalState);
                if (broken != null)
                {
                    return new WaitStop(StopCauses.ColonistMentalBreak, broken);
                }
            }

            if (!turnedOff.Contains(StopCauses.HostileCountIncreased) && now.HostileCount > start.HostileCount)
            {
                return new WaitStop(StopCauses.HostileCountIncreased, null);
            }

            if (!turnedOff.Contains(StopCauses.ColonistInjured))
            {
                ColonistView? injured = FirstChangedColonist(start, now, (before, after) => after.Health < before.Health);
                if (injured != null)
                {
                    return new WaitStop(StopCauses.ColonistInjured, injured);
                }
            }

            if (!turnedOff.Contains(StopCauses.FireNearColonists))
            {
                ColonistView? nearFire = FirstChangedColonist(start, now, (before, after) => IsNearFire(after, now.Fires) && !IsNearFire(before, start.Fires));
                if (nearFire != null)
                {
                    return new WaitStop(StopCauses.FireNearColonists, nearFire);
                }
            }

            return null;
        }

        private static ColonistView? FirstChangedColonist(GameView start, GameView now, Func<ColonistView, ColonistView, bool> changed)
        {
            foreach (ColonistView after in now.Colonists)
            {
                ColonistView? before = start.Colonists.Find(colonist => colonist.Id == after.Id);
                if (before != null && changed(before, after))
                {
                    return after;
                }
            }
            return null;
        }

        private static bool IsNearFire(ColonistView colonist, List<MapCell> fires)
        {
            foreach (MapCell fire in fires)
            {
                int dx = fire.X - colonist.Position.X;
                int dz = fire.Z - colonist.Position.Z;
                if (fire.Map == colonist.Position.Map && dx * dx + dz * dz <= FireDistanceCells * FireDistanceCells)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
