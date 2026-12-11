using System;
using ColonyAgents.Core;
using RimWorld;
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
                OutdoorCelsius = (int)Math.Round(map.mapTemperature.OutdoorTemp, MidpointRounding.AwayFromZero),
            };
        }
    }
}
