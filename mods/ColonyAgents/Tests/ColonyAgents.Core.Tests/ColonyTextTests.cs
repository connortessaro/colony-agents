using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ColonyTextTests
    {
        private static readonly ColonyFacts Spring = new ColonyFacts
        {
            Date = "5th of Aprimay, 5500",
            Hour = 14,
            Season = "spring",
            DaysSinceLanding = 3,
            Weather = "Rain",
            OutdoorCelsius = -4,
        };

        [Fact]
        public void TimeNamesTheDateHourSeasonAndDaysSinceLanding()
        {
            Assert.Equal("5th of Aprimay, 5500, hour 14, spring, 3 days since landing", ColonyText.TimeText(Spring));
            Assert.EndsWith("1 day since landing", ColonyText.TimeText(Spring with { DaysSinceLanding = 1 }));
        }

        [Fact]
        public void WeatherNamesTheWeatherAndTheOutdoorTemperature()
        {
            Assert.Equal("Rain, -4C outside", ColonyText.WeatherText(Spring));
        }

        [Fact]
        public void AnUnknownTimeOrWeatherSaysUnknown()
        {
            Assert.Equal("unknown", ColonyText.TimeText(new ColonyFacts()));
            Assert.Equal("unknown", ColonyText.WeatherText(new ColonyFacts()));
        }
    }
}
