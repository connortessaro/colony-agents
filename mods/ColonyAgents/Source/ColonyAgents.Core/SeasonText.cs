using System;

namespace ColonyAgents.Core
{
    public abstract record SeasonOutlook(int ColdestCelsius);

    public sealed record ChangingSeasons(string Next, int DaysUntilNext, int DaysUntilWinter, int ColdestCelsius) : SeasonOutlook(ColdestCelsius);

    public sealed record OneSeasonAllYear(string Season, int ColdestCelsius) : SeasonOutlook(ColdestCelsius);

    public static class SeasonText
    {
        public const string Winter = "winter";

        public static string Line(SeasonOutlook outlook)
        {
            string coldest = "the coldest part of the year averages " + outlook.ColdestCelsius + "C outside";
            switch (outlook)
            {
                case ChangingSeasons { DaysUntilWinter: 0 } changing:
                    return Winter + " now, " + changing.Next + " in " + DaysText(changing.DaysUntilNext) + "; " + coldest;
                case ChangingSeasons changing when changing.Next == Winter:
                    return Winter + " in " + DaysText(changing.DaysUntilWinter) + "; " + coldest;
                case ChangingSeasons changing:
                    return changing.Next + " in " + DaysText(changing.DaysUntilNext) + ", " + Winter + " in " + DaysText(changing.DaysUntilWinter) + "; " + coldest;
                case OneSeasonAllYear always:
                    return always.Season + " all year; " + coldest;
                default:
                    throw new ArgumentOutOfRangeException(nameof(outlook), outlook, "an unknown season outlook");
            }
        }

        private static string DaysText(int days)
        {
            return days == 1 ? "1 day" : days + " days";
        }
    }
}
