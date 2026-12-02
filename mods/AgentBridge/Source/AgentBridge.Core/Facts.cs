using System;
using System.Collections.Generic;

namespace AgentBridge.Core
{
    public static class Facts
    {
        public const double TicksPerHour = 2500;
        public const double NutritionPerAdultPerDay = 1.6;

        public static double? HoursToBleedOut(int ticksUntilBleedOut)
        {
            if (ticksUntilBleedOut == int.MaxValue)
            {
                return null;
            }
            return ticksUntilBleedOut / TicksPerHour;
        }

        public static string? WhyNotSelfTend(string name, bool downed, bool selfTend, bool doctorWorkDisabled)
        {
            if (downed)
            {
                return name + " is downed. Downed pawns do no work.";
            }
            if (doctorWorkDisabled)
            {
                return name + " cannot do Doctor work.";
            }
            if (!selfTend)
            {
                return "Self-tend is off for " + name + ".";
            }
            return null;
        }

        public static double? RunwayDays(FoodSeen food)
        {
            if (food.Eaters <= 0)
            {
                return null;
            }
            return food.Nutrition / (food.Eaters * NutritionPerAdultPerDay);
        }

        public static double Cells(int x1, int z1, int x2, int z2)
        {
            double dx = x1 - x2;
            double dz = z1 - z2;
            return Math.Sqrt(dx * dx + dz * dz);
        }

        public static ColonistSeen? NearestColonist(int x, int z, IEnumerable<ColonistSeen> colonists, out double cells)
        {
            ColonistSeen? nearest = null;
            cells = double.MaxValue;
            foreach (ColonistSeen colonist in colonists)
            {
                double distance = Cells(x, z, colonist.X, colonist.Z);
                if (distance < cells)
                {
                    nearest = colonist;
                    cells = distance;
                }
            }
            return nearest;
        }

        public static int Percent(double fraction) => (int)Math.Round(fraction * 100, MidpointRounding.AwayFromZero);

        public static int? Percent(double? fraction) => fraction.HasValue ? Percent(fraction.Value) : (int?)null;

        public static double? Round(double? value, int digits) => value.HasValue ? Round(value.Value, digits) : (double?)null;

        public static double Round(double value, int digits) => Math.Round(value, digits, MidpointRounding.AwayFromZero);
    }
}
