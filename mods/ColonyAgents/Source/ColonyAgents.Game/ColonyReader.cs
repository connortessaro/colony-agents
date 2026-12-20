using System;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ColonyAgents.Game
{
    public static class ColonyReader
    {
        public static ColonyFacts TimeAndWeather(Pawn pawn)
        {
            Map? map = pawn.MapHeld;
            if (map == null)
                return new ColonyFacts();
            return new ColonyFacts
            {
                Date = GenDate.DateFullStringAt(GenTicks.TicksAbs, Find.WorldGrid.LongLatOf(map.Tile)),
                Hour = GenLocalDate.HourOfDay(map),
                Season = GenLocalDate.Season(map).Label(),
                DaysSinceLanding = GenDate.DaysPassedSinceSettle,
                Weather = map.weatherManager.curWeather.LabelCap.ToString(),
                OutdoorCelsius = Celsius(map.mapTemperature.OutdoorTemp),
                Seasons = Outlook(map),
            };
        }

        public static int Celsius(float temperature)
        {
            return (int)Math.Round(temperature, MidpointRounding.AwayFromZero);
        }

        private static SeasonOutlook Outlook(Map map)
        {
            Vector2 longLat = Find.WorldGrid.LongLatOf(map.Tile);
            long now = GenTicks.TicksAbs;
            int coldest = Celsius(Enumerable.Range(0, 12).Min(twelfth => GenTemperature.AverageTemperatureAtTileForTwelfth(map.Tile, (Twelfth)twelfth)));
            Season season = GenDate.Season(now, longLat);
            if (season == Season.PermanentSummer)
                return new OneSeasonAllYear(Word(Season.Summer), coldest);
            if (season == Season.PermanentWinter)
                return new OneSeasonAllYear(Word(Season.Winter), coldest);
            int daysUntilNext = DaysUntil(now, longLat, later => later != season);
            Season next = GenDate.Season(now + (long)daysUntilNext * GenDate.TicksPerDay, longLat);
            int daysUntilWinter = season == Season.Winter ? 0 : DaysUntil(now, longLat, later => later == Season.Winter);
            return new ChangingSeasons(Word(next), daysUntilNext, daysUntilWinter, coldest);
        }

        private static int DaysUntil(long now, Vector2 longLat, Func<Season, bool> reached)
        {
            for (int days = 1; days <= GenDate.DaysPerYear; days++)
            {
                if (reached(GenDate.Season(now + (long)days * GenDate.TicksPerDay, longLat)))
                    return days;
            }
            throw new InvalidOperationException("the season stays the same for a whole year at " + longLat);
        }

        private static string Word(Season season)
        {
            return season.ToString().ToLowerInvariant();
        }
    }
}
