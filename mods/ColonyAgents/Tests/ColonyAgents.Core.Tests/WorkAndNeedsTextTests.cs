using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class WorkAndNeedsTextTests
    {
        private static readonly FoodEaters ThreeColonists = new FoodEaters(Colonists: 3, Prisoners: 0, Animals: 0);

        private static ColonistFacts Ann(ColonyNeeds? needs = null, IReadOnlyList<WorkPriorityReading>? priorities = null, IReadOnlyList<ScheduleKind>? schedule = null, int hour = 14)
        {
            return new ColonistFacts("Ann", 31, 10, 10, "sowing rice plant", new NeedReading[0])
            {
                WorkPriorities = priorities ?? new WorkPriorityReading[0],
                Schedule = schedule ?? new ScheduleKind[0],
                ColonyNeeds = needs,
                Colony = new ColonyFacts { Date = "5th of Aprimay, 5500", Hour = hour, Season = "spring" },
            };
        }

        private static string Line(string prompt, string start)
        {
            return prompt.Split('\n').Single(line => line.TrimStart().StartsWith(start));
        }

        [Fact]
        public void MyPrioritiesAreGroupedByNumberWithTheOnesIAmNotDoingAndCannotDoApart()
        {
            var priorities = new[]
            {
                new WorkPriorityReading("Doctor", 1, false),
                new WorkPriorityReading("Growing", 1, false),
                new WorkPriorityReading("Hauling", 3, false),
                new WorkPriorityReading("Research", 0, false),
                new WorkPriorityReading("Hunting", 0, true),
            };

            string prompt = PerceptionText.Format(Ann(priorities: priorities));

            Assert.Equal("1: Doctor, Growing", Line(prompt, "1:").Trim());
            Assert.Equal("3: Hauling", Line(prompt, "3:").Trim());
            Assert.Contains("Research", Line(prompt, "not doing:"));
            Assert.Contains("Hunting", Line(prompt, "cannot do:"));
        }

        [Fact]
        public void MyScheduleNamesItsHoursAndWhatThisHourIs()
        {
            List<ScheduleKind> schedule = ScheduleRules.Default.ToList();

            string line = Line(PerceptionText.Format(Ann(schedule: schedule, hour: 23)), "My schedule:");

            Assert.Contains("sleep 22-5", line);
            Assert.Contains("anything 6-21", line);
            Assert.Contains("hour 23 is sleep", line);
        }

        [Fact]
        public void ColonyNeedsGiveDaysOfFoodBedsAgainstColonistsAndReadyCrops()
        {
            var needs = new ColonyNeeds(FoodNutrition: 9, ForbiddenFoodNutrition: 0, FoodNutritionPerDay: 3, ThreeColonists, BedsForColonists: 1)
            {
                HasGrowingZone = true,
                ReadyCrops = new[] { new CropReading("Rice plant", 24), new CropReading("Corn plant", 6) },
            };

            string prompt = PerceptionText.Format(Ann(needs));

            Assert.Contains("about 3 days left for 3 colonists", Line(prompt, "Food:"));
            Assert.Equal("Beds: 1 for 3 colonists", Line(prompt, "Beds:").Trim());
            Assert.Contains("Rice plant x24", Line(prompt, "Crops ready to harvest:"));
            Assert.Contains("Corn plant x6", Line(prompt, "Crops ready to harvest:"));
        }

        [Fact]
        public void WithNoGrowingZoneTheCropsLineSaysSo()
        {
            var needs = new ColonyNeeds(0, 0, 3, ThreeColonists, 0);

            string prompt = PerceptionText.Format(Ann(needs));

            Assert.Contains("no growing zone", Line(prompt, "Crops ready to harvest:"));
            Assert.Contains("none left", Line(prompt, "Food:"));
        }

        [Fact]
        public void AwayFromAMapTheColonyNeedsAreLeftOut()
        {
            Assert.DoesNotContain("Colony needs:", PerceptionText.Format(Ann()));
        }
    }
}
