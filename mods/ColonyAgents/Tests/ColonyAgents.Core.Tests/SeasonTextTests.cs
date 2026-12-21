using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class SeasonTextTests
    {
        private static void AssertInOrder(string line, params string[] facts)
        {
            int from = 0;
            foreach (string fact in facts)
            {
                int at = line.IndexOf(fact, from, System.StringComparison.Ordinal);
                Assert.True(at >= 0, "'" + fact + "' missing after position " + from + " in: " + line);
                from = at + fact.Length;
            }
        }

        private static string SeasonsLine(SeasonOutlook outlook)
        {
            var facts = new ColonistFacts("Ann", 31, 10, 10, "sowing rice plant", new NeedReading[0])
            {
                Colony = new ColonyFacts { Date = "5th of Aprimay, 5500", Hour = 14, Season = "spring", Seasons = outlook },
            };
            return PerceptionText.Format(facts).Split('\n').Single(line => line.StartsWith("Seasons:"));
        }

        [Fact]
        public void TheComingSeasonComesFirstThenTheDaysUntilWinterAndHowColdItGets()
        {
            string line = SeasonText.Line(new ChangingSeasons("summer", 11, 41, -8));

            AssertInOrder(line, "summer", "11 days", "winter", "41 days", "-8C");
        }

        [Fact]
        public void WhenWinterComesNextItIsNamedOnce()
        {
            string line = SeasonText.Line(new ChangingSeasons("winter", 3, 3, -15));

            AssertInOrder(line, "winter", "3 days", "-15C");
            Assert.Single(line.Split(' '), word => word.StartsWith("winter"));
        }

        [Fact]
        public void InWinterTheLineSaysSoAndNamesTheDaysUntilSpring()
        {
            string line = SeasonText.Line(new ChangingSeasons("spring", 12, 0, -20));

            AssertInOrder(line, "winter now", "spring", "12 days", "-20C");
        }

        [Fact]
        public void OneDayIsSingular()
        {
            Assert.Contains("1 day", SeasonText.Line(new ChangingSeasons("winter", 1, 1, -5)));
            Assert.DoesNotContain("1 days", SeasonText.Line(new ChangingSeasons("winter", 1, 1, -5)));
        }

        [Fact]
        public void APlaceWithOneSeasonAllYearSaysSo()
        {
            AssertInOrder(SeasonText.Line(new OneSeasonAllYear("summer", 24)), "summer all year", "24C");
            AssertInOrder(SeasonText.Line(new OneSeasonAllYear("winter", -38)), "winter all year", "-38C");
        }

        [Fact]
        public void TheSeasonsLineFollowsTheTimeLineAndIsLeftOutWhenUnknown()
        {
            Assert.Contains("41 days", SeasonsLine(new ChangingSeasons("summer", 11, 41, -8)));
            string withoutSeasons = PerceptionText.Format(new ColonistFacts("Ann", 31, 10, 10, "sowing rice plant", new NeedReading[0]));
            Assert.DoesNotContain("Seasons:", withoutSeasons);
        }
    }
}
