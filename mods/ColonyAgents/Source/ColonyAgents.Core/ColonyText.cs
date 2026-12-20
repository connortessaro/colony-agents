using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public static class ColonyText
    {
        public const int MostLabelCharacters = 30;

        internal static int CellsAway(int fromX, int fromZ, int toX, int toZ)
        {
            return (int)Math.Round(Math.Sqrt(Math.Pow(toX - fromX, 2) + Math.Pow(toZ - fromZ, 2)), MidpointRounding.AwayFromZero);
        }

        internal static string AwayText(int distance)
        {
            if (distance == 0)
                return "on your cell";
            return distance == 1 ? "1 cell away" : distance + " cells away";
        }

        public static string TimeText(ColonyFacts colony)
        {
            if (colony.Date.Length == 0)
                return "unknown";
            string days = colony.DaysSinceLanding == 1 ? "1 day" : colony.DaysSinceLanding + " days";
            return Shorten(colony.Date) + ", hour " + colony.Hour + ", " + Shorten(colony.Season) + ", " + days + " since landing";
        }

        public static string WeatherText(ColonyFacts colony)
        {
            if (colony.Weather.Length == 0)
                return "unknown";
            return Shorten(colony.Weather) + ", " + colony.OutdoorCelsius + "C outside";
        }

        internal static IEnumerable<string> Capped(IEnumerable<string> entries, int most)
        {
            List<string> all = entries.ToList();
            foreach (string entry in all.Take(most))
                yield return entry;
            if (all.Count > most)
                yield return "and " + (all.Count - most) + " more";
        }

        internal static string Shorten(string label)
        {
            return label.Length <= MostLabelCharacters ? label : label.Substring(0, MostLabelCharacters - 3) + "...";
        }
    }
}
