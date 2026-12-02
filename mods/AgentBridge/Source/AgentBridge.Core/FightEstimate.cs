using System;

namespace AgentBridge.Core
{
    public sealed class FighterSeen
    {
        public string Id = "";
        public int X;
        public int Z;
        public double MoveSpeedCellsPerSecond;
        public double HealthFraction = 1.0;
        public double? HoursToBleedOut;
        public string? WeaponLabel;
        public double? RangeCells;
        public double? RangedDamagePerSecond;
        public double? MeleeDamagePerSecond;
    }

    // A fight estimate. The reply labels it as an estimate, not a fact.
    public static class FightEstimate
    {
        private const double AdultHealth = 100.0;

        public static double? DamagePerSecondWithin(double? rangedDamagePerSecond, double? meleeDamagePerSecond, double? rangeCells, double cells)
        {
            if (rangeCells == null)
            {
                return meleeDamagePerSecond;
            }
            if (cells > rangeCells)
            {
                return rangedDamagePerSecond;
            }
            return BestDamagePerSecond(rangedDamagePerSecond, meleeDamagePerSecond);
        }

        public static double? BestDamagePerSecond(double? rangedDamagePerSecond, double? meleeDamagePerSecond)
        {
            if (rangedDamagePerSecond == null) return meleeDamagePerSecond;
            if (meleeDamagePerSecond == null) return rangedDamagePerSecond;
            return Math.Max(rangedDamagePerSecond.Value, meleeDamagePerSecond.Value);
        }

        public static Json Compare(FighterSeen a, FighterSeen b, double cells)
        {
            string faster = a.MoveSpeedCellsPerSecond == b.MoveSpeedCellsPerSecond
                ? "even"
                : (b.MoveSpeedCellsPerSecond > a.MoveSpeedCellsPerSecond ? "b" : "a");
            double gap = Math.Round(Math.Abs(a.MoveSpeedCellsPerSecond - b.MoveSpeedCellsPerSecond), 2);
            double? secondsUntilBReachesA = b.MoveSpeedCellsPerSecond > a.MoveSpeedCellsPerSecond && cells > 0
                ? Math.Round(cells / (b.MoveSpeedCellsPerSecond - a.MoveSpeedCellsPerSecond), 1)
                : null;

            double? dpsOnA = DamagePerSecondWithin(b.RangedDamagePerSecond, b.MeleeDamagePerSecond, b.RangeCells, cells);
            double? dpsOnB = DamagePerSecondWithin(a.RangedDamagePerSecond, a.MeleeDamagePerSecond, a.RangeCells, cells);
            double healthA = AdultHealth * a.HealthFraction;
            double healthB = AdultHealth * b.HealthFraction;
            double? secondsToDownA = dpsOnA > 0 ? Math.Round(healthA / dpsOnA.Value, 1) : null;
            double? secondsToDownB = dpsOnB > 0 ? Math.Round(healthB / dpsOnB.Value, 1) : null;
            string likelyFirstDowned = secondsToDownA == null && secondsToDownB == null
                ? "nobody (no damage numbers)"
                : secondsToDownA == null ? "b"
                : secondsToDownB == null ? "a"
                : (secondsToDownA < secondsToDownB ? "a" : "b");
            string basis = "a takes " + Format(dpsOnA) + " damage per second against " + Math.Round(healthA, 0)
                + " hp; b takes " + Format(dpsOnB) + " against " + Math.Round(healthB, 0)
                + " hp; contact in " + (secondsUntilBReachesA == null ? "never (b does not close the gap)" : secondsUntilBReachesA + " s") + ".";

            return Json.Object(
                ("a", Fighter(a)),
                ("b", Fighter(b)),
                ("cells", Math.Round(cells, 1)),
                ("faster", faster),
                ("speedGapCellsPerSecond", gap),
                ("secondsUntilBReachesA", secondsUntilBReachesA),
                ("estimate", Json.Object(
                    ("label", "estimate, not a fact"),
                    ("likelyFirstDowned", likelyFirstDowned),
                    ("secondsToDownA", secondsToDownA),
                    ("secondsToDownB", secondsToDownB),
                    ("basis", basis))));
        }

        private static Json Fighter(FighterSeen fighter)
        {
            return Json.Object(
                ("id", fighter.Id),
                ("moveSpeedCellsPerSecond", Facts.Round(fighter.MoveSpeedCellsPerSecond, 2)),
                ("healthPercent", Facts.Percent(fighter.HealthFraction)),
                ("hoursToBleedOut", Facts.Round(fighter.HoursToBleedOut, 1)),
                ("weapon", fighter.WeaponLabel),
                ("rangeCells", fighter.RangeCells.HasValue ? Facts.Round(fighter.RangeCells.Value, 1) : (double?)null),
                ("rangedDamagePerSecond", Facts.Round(fighter.RangedDamagePerSecond, 1)),
                ("meleeDamagePerSecond", Facts.Round(fighter.MeleeDamagePerSecond, 1)));
        }

        private static string Format(double? value) => value.HasValue ? Facts.Round(value.Value, 1).ToString() : "0";
    }
}
