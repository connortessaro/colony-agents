using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record GroundCell(bool Standable, string Cover, int BlockPercent);

    public sealed record CoverSpot(int X, int Z, string Cover, int BlockPercent);

    public static class CoverRules
    {
        public const int SearchRadius = 4;
        public const int LeastBlockPercent = 20;
        public const int StandableSearchCells = 3;
        public const string NoHostiles = "no hostile is on the map, so there is nothing to take cover from; retreat_to moves you without looking for cover";

        private static readonly (int X, int Z)[] Neighbours =
        {
            (0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1), (-1, 0), (-1, 1),
        };

        public static IReadOnlyList<CoverSpot> Spots(Func<int, int, GroundCell?> groundAt, int askedX, int askedZ, int hostileX, int hostileZ)
        {
            var spots = new List<(CoverSpot Spot, double Distance)>();
            for (int x = askedX - SearchRadius; x <= askedX + SearchRadius; x++)
            {
                for (int z = askedZ - SearchRadius; z <= askedZ + SearchRadius; z++)
                {
                    double distance = Distance(x - askedX, z - askedZ);
                    if (distance > SearchRadius)
                        continue;
                    GroundCell? cell = groundAt(x, z);
                    if (cell == null || !cell.Standable)
                        continue;
                    CoverSpot spot = CoverAt(groundAt, x, z, hostileX, hostileZ);
                    if (spot.BlockPercent >= LeastBlockPercent)
                        spots.Add((spot, distance));
                }
            }
            return spots
                .OrderByDescending(each => each.Spot.BlockPercent)
                .ThenBy(each => each.Distance)
                .ThenBy(each => each.Spot.X)
                .ThenBy(each => each.Spot.Z)
                .Select(each => each.Spot)
                .ToList();
        }

        public static string OutsideMap(int x, int z, int width, int height)
        {
            return Cell(x, z) + " is outside the map, which runs from (0,0) to " + Cell(width - 1, height - 1);
        }

        public static string NowhereToStand(int x, int z)
        {
            return "there is no cell to stand on within " + StandableSearchCells + " cells of " + Cell(x, z);
        }

        public static string CannotReach(int x, int z)
        {
            return "you cannot reach " + Cell(x, z);
        }

        public static string AlreadyThere(int x, int z)
        {
            return "you already stand at " + Cell(x, z);
        }

        public static string NoCover(int askedX, int askedZ)
        {
            return "no cover within " + SearchRadius + " cells of " + Cell(askedX, askedZ) + " faces the hostiles; attack from where you stand or retreat_to another cell";
        }

        public static string TakingCover(CoverSpot spot)
        {
            return "going to " + Cell(spot.X, spot.Z) + ", behind " + spot.Cover + ", which blocks about " + spot.BlockPercent + "% of shots from the hostiles";
        }

        public static string AlreadyInCover(CoverSpot spot)
        {
            return "you already stand at " + Cell(spot.X, spot.Z) + ", behind " + spot.Cover + ", which blocks about " + spot.BlockPercent + "% of shots from the hostiles";
        }

        public static string Retreating(int x, int z)
        {
            return "retreating to " + Cell(x, z);
        }

        private static string Cell(int x, int z)
        {
            return "(" + x + "," + z + ")";
        }

        private static CoverSpot CoverAt(Func<int, int, GroundCell?> groundAt, int x, int z, int hostileX, int hostileZ)
        {
            double towardHostiles = Angle(hostileX - x, hostileZ - z);
            double shotsThrough = 1;
            double strongest = 0;
            string strongestCover = "";
            foreach ((int dx, int dz) in Neighbours)
            {
                GroundCell? neighbour = groundAt(x + dx, z + dz);
                if (neighbour == null || neighbour.BlockPercent <= 0)
                    continue;
                double offAngle = AngleBetween(Angle(dx, dz), towardHostiles);
                if (dx != 0 && dz != 0)
                    offAngle *= 1.75;
                double blocked = neighbour.BlockPercent / 100.0 * ShareFacingTheShot(offAngle);
                if (blocked <= 0)
                    continue;
                shotsThrough *= 1 - blocked;
                if (blocked > strongest)
                {
                    strongest = blocked;
                    strongestCover = neighbour.Cover;
                }
            }
            return new CoverSpot(x, z, strongestCover, (int)Math.Round((1 - shotsThrough) * 100, MidpointRounding.AwayFromZero));
        }

        private static double ShareFacingTheShot(double offAngle)
        {
            if (offAngle < 15)
                return 1;
            if (offAngle < 27)
                return 0.8;
            if (offAngle < 40)
                return 0.6;
            if (offAngle < 52)
                return 0.4;
            if (offAngle < 65)
                return 0.2;
            return 0;
        }

        private static double Angle(int dx, int dz)
        {
            return Math.Atan2(dz, dx) * 180 / Math.PI;
        }

        private static double AngleBetween(double first, double second)
        {
            double difference = Math.Abs(first - second) % 360;
            return difference > 180 ? 360 - difference : difference;
        }

        private static double Distance(int dx, int dz)
        {
            return Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
