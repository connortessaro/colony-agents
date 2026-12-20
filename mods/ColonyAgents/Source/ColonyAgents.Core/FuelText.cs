using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record WoodBurner(string Label, double WoodPerDay);

    public sealed record FuelSupply(int Wood, IReadOnlyList<WoodBurner> Burners);

    public static class FuelText
    {
        public static string Line(FuelSupply fuel)
        {
            string wood = fuel.Wood + " wood";
            if (fuel.Burners.Count == 0)
                return wood + "; nothing burns wood yet";
            double woodPerDay = fuel.Burners.Sum(burner => burner.WoodPerDay);
            string burners = string.Join(", ", fuel.Burners
                .GroupBy(burner => burner.Label)
                .OrderBy(kind => kind.Key, StringComparer.Ordinal)
                .Select(kind => kind.Count() > 1 ? kind.Key + " x" + kind.Count() : kind.Key));
            string burn = fuel.Burners.Count == 1 ? " burns " : " burn ";
            return wood + "; " + burners + burn + WholeWood(woodPerDay) + " a day, enough for " + LastingText(fuel.Wood / woodPerDay);
        }

        private static int WholeWood(double wood)
        {
            return Math.Max(1, (int)Math.Round(wood, MidpointRounding.AwayFromZero));
        }

        private static string LastingText(double days)
        {
            if (days < 1)
                return "less than a day";
            int wholeDays = (int)Math.Floor(days);
            return wholeDays == 1 ? "1 day" : wholeDays + " days";
        }
    }
}
