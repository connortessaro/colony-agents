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
            Assert.Contains("1 for 3 colonists", Line(prompt, "Beds:"));
            Assert.Contains("Rice plant x24", Line(prompt, "Crops ready to harvest:"));
            Assert.Contains("Corn plant x6", Line(prompt, "Crops ready to harvest:"));
        }

        [Fact]
        public void AFireNearTheColonyListsItsCellsNearestFirstWithHowFarTheyAre()
        {
            var needs = new ColonyNeeds(9, 0, 3, ThreeColonists, 3)
            {
                FiresNearTheColony = new[] { new FireCell(40, 10), new FireCell(35, 10), new FireCell(36, 10) },
            };

            string line = Line(PerceptionText.Format(Ann(needs)), "Fire near the colony");

            Assert.Contains("(35,10), (36,10), (40,10)", line);
            Assert.Contains("25 to 30 cells away", line);
        }

        [Fact]
        public void ManyFiresNearTheColonyListTheNearestAndCountTheRest()
        {
            var needs = new ColonyNeeds(9, 0, 3, ThreeColonists, 3)
            {
                FiresNearTheColony = Enumerable.Range(1, FireRules.MostCellsListed + 4).Select(east => new FireCell(10 + east, 10)).ToList(),
            };

            string line = Line(PerceptionText.Format(Ann(needs)), "Fire near the colony");

            Assert.Contains("(11,10)", line);
            Assert.DoesNotContain("(" + (11 + FireRules.MostCellsListed) + ",10)", line);
            Assert.Contains("4 more burning cells", line);
        }

        [Theory]
        [InlineData(9, 18, "grew from 9 to 18 burning cells since I last looked")]
        [InlineData(18, 9, "shrank from 18 to 9 burning cells since I last looked")]
        [InlineData(9, 9, "held at 9 burning cells since I last looked")]
        [InlineData(2, 1, "shrank from 2 to 1 burning cell since I last looked")]
        public void AFireNearTheColonySaysHowItChangedSinceILastLooked(int burningWhenILastLooked, int burningNow, string change)
        {
            var needs = new ColonyNeeds(9, 0, 3, ThreeColonists, 3)
            {
                FiresNearTheColony = Enumerable.Range(1, burningNow).Select(east => new FireCell(30 + east, 10)).ToList(),
                FiresNearTheColonyWhenILastLooked = burningWhenILastLooked,
            };

            string line = Line(PerceptionText.Format(Ann(needs)), "Fire near the colony");

            Assert.EndsWith(change, line.TrimEnd());
        }

        [Fact]
        public void AFireThatStartedSinceILastLookedHasNoChangeToTell()
        {
            var needs = new ColonyNeeds(9, 0, 3, ThreeColonists, 3)
            {
                FiresNearTheColony = new[] { new FireCell(35, 10), new FireCell(36, 10) },
            };

            string line = Line(PerceptionText.Format(Ann(needs)), "Fire near the colony");

            Assert.DoesNotContain("since I last looked", line);
        }

        [Fact]
        public void WithNoFireNearTheColonyTheNeedsNameNoFire()
        {
            string prompt = PerceptionText.Format(Ann(new ColonyNeeds(9, 0, 3, ThreeColonists, 3)));

            Assert.DoesNotContain(prompt.Split('\n'), line => line.TrimStart().StartsWith("Fire"));
        }

        [Fact]
        public void WithNoGrowingZoneTheCropsLineSaysSo()
        {
            var needs = new ColonyNeeds(0, 0, 3, ThreeColonists, 0);

            string prompt = PerceptionText.Format(Ann(needs));

            Assert.Contains("no growing zone", Line(prompt, "Crops ready to harvest:"));
            Assert.Contains("none left", Line(prompt, "Food:"));
        }

        [Theory]
        [InlineData(3, 0, "3 for 3 colonists", "0 in a roofed bedroom")]
        [InlineData(3, 2, "3 for 3 colonists", "2 in a roofed bedroom")]
        [InlineData(4, 4, "4 for 3 colonists", "4 in a roofed bedroom")]
        public void TheBedsLineCountsTheBedsInARoofedBedroom(int beds, int roofed, string bedsForColonists, string inARoofedBedroom)
        {
            var needs = new ColonyNeeds(9, 0, 3, ThreeColonists, beds) { BedsInRoofedBedrooms = roofed };

            string line = Line(PerceptionText.Format(Ann(needs)), "Beds:");

            Assert.Contains(bedsForColonists, line);
            Assert.Contains(inARoofedBedroom, line);
        }

        [Fact]
        public void WithNoBedsTheBedsLineLeavesOutTheRoofedBedrooms()
        {
            string line = Line(PerceptionText.Format(Ann(new ColonyNeeds(9, 0, 3, ThreeColonists, 0))), "Beds:");

            Assert.Contains("0 for 3 colonists", line);
            Assert.DoesNotContain("roofed", line);
        }

        [Fact]
        public void WithNoBenchToCookAtTheCookingLineSaysNobodyCanCookAndWhoHasCookingWork()
        {
            var cooking = new CookingReading(new string[0], 0, new[] { new WorkerPriority("Shad", 2), new WorkerPriority("Anna", 1) });
            var needs = new ColonyNeeds(9, 0, 3, ThreeColonists, 3) { Cooking = cooking };

            string line = Line(PerceptionText.Format(Ann(needs)), "Cooking:");

            Assert.Contains("no campfire or stove", line);
            Assert.Contains("Anna 1, Shad 2", line);
        }

        [Fact]
        public void ABenchWithNoMealBillIsNamedWithNobodyCooking()
        {
            var cooking = new CookingReading(new[] { "Campfire", "Campfire" }, 0, new WorkerPriority[0]);
            var needs = new ColonyNeeds(9, 0, 3, ThreeColonists, 3) { Cooking = cooking };

            string line = Line(PerceptionText.Format(Ann(needs)), "Cooking:");

            Assert.Contains("Campfire x2", line);
            Assert.Contains("no meal bill", line);
            Assert.Contains("nobody has Cooking work", line);
        }

        [Theory]
        [InlineData(1, "1 meal bill at Fueled stove")]
        [InlineData(3, "3 meal bills at Fueled stove")]
        public void MealBillsAreCountedAtTheirBench(int bills, string billsAtTheBench)
        {
            var cooking = new CookingReading(new[] { "Fueled stove" }, bills, new[] { new WorkerPriority("Anna", 2) });
            var needs = new ColonyNeeds(9, 0, 3, ThreeColonists, 3) { Cooking = cooking };

            string line = Line(PerceptionText.Format(Ann(needs)), "Cooking:");

            Assert.Contains(billsAtTheBench, line);
            Assert.Contains("Anna 2", line);
        }

        [Fact]
        public void WithoutACookingReadingTheCookingLineIsLeftOut()
        {
            Assert.DoesNotContain("Cooking:", PerceptionText.Format(Ann(new ColonyNeeds(9, 0, 3, ThreeColonists, 3))));
        }

        [Fact]
        public void AwayFromAMapTheColonyNeedsAreLeftOut()
        {
            Assert.DoesNotContain("Colony needs:", PerceptionText.Format(Ann()));
        }
    }
}
