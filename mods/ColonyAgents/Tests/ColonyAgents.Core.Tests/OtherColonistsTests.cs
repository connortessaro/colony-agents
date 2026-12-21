using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class OtherColonistsTests
    {
        private const int FromX = 59;
        private const int FromZ = 95;

        private static string[] Lines(params OtherColonist[] others)
        {
            return OtherColonists.Lines(others, FromX, FromZ).ToArray();
        }

        private static OtherColonist Olive()
        {
            return new OtherColonist("Olive", 62, 99, "cutting an oak tree")
            {
                MoodPercent = 41,
                FoodPercent = 73,
                HealthPercent = 88,
            };
        }

        [Fact]
        public void EachOtherColonistGetsOneLineWithCellJobMoodFoodAndHealth()
        {
            string line = Assert.Single(Lines(Olive()));

            Assert.StartsWith("Olive", line);
            Assert.Contains("(62,99)", line);
            Assert.Contains("cutting an oak tree", line);
            Assert.Contains("41%", line);
            Assert.Contains("73%", line);
            Assert.Contains("88%", line);
        }

        [Fact]
        public void DraftedDownedAndBleedingShowOnlyWhenTrue()
        {
            string calm = Assert.Single(Lines(Olive()));
            string hurt = Assert.Single(Lines(Olive() with { Drafted = true, Downed = true, Bleeding = true, Tending = TendingNeed.OutOfBed }));

            foreach (string flag in new[] { "drafted", "downed", "bleeding", "needs tending" })
            {
                Assert.DoesNotContain(flag, calm);
                Assert.Contains(flag, hurt);
            }
        }

        [Fact]
        public void AColonistWhoNeedsTendingSaysWhetherTheyLieInABed()
        {
            string inBed = Assert.Single(Lines(Olive() with { Tending = TendingNeed.InBed }));
            string outOfBed = Assert.Single(Lines(Olive() with { Tending = TendingNeed.OutOfBed }));

            Assert.Contains("needs tending in bed", inBed);
            Assert.DoesNotContain("out of bed", inBed);
            Assert.Contains("needs tending out of bed", outOfBed);
            Assert.DoesNotContain("in bed", outOfBed);
        }

        [Fact]
        public void ShowsTheThreeHighestWorkPrioritiesLowestNumberFirstAndSkipsOffAndCannotDo()
        {
            OtherColonist olive = Olive() with
            {
                WorkPriorities = new[]
                {
                    new WorkPriorityReading("Firefighter", 1, false),
                    new WorkPriorityReading("Doctor", 3, false),
                    new WorkPriorityReading("Cooking", 2, false),
                    new WorkPriorityReading("Hunting", 0, false),
                    new WorkPriorityReading("Mining", 0, true),
                    new WorkPriorityReading("Construction", 2, false),
                },
            };

            string line = Assert.Single(Lines(olive));

            Assert.Contains("Firefighter 1", line);
            Assert.Contains("Cooking 2", line);
            Assert.Contains("Construction 2", line);
            Assert.True(line.IndexOf("Firefighter") < line.IndexOf("Cooking") && line.IndexOf("Cooking") < line.IndexOf("Construction"));
            Assert.DoesNotContain("Doctor", line);
            Assert.DoesNotContain("Hunting", line);
            Assert.DoesNotContain("Mining", line);
        }

        [Fact]
        public void ThePlanNoteIsCutToItsFirst120CharactersOnOneLine()
        {
            string firstPart = new string('a', 60) + "\n" + new string('b', 59);
            OtherColonist olive = Olive() with { PlanNote = firstPart + "TAIL" };

            string line = Assert.Single(Lines(olive));

            Assert.Equal(OtherColonists.MostPlanNoteCharacters, firstPart.Length);
            Assert.Contains(firstPart.Replace('\n', ' '), line);
            Assert.DoesNotContain("TAIL", line);
            Assert.DoesNotContain("\n", line);
        }

        [Fact]
        public void ALongNameAndJobAreCut()
        {
            string longName = new string('N', 200);
            string longJob = new string('j', 200);

            string line = Assert.Single(Lines(new OtherColonist(longName, 62, 99, longJob)));

            Assert.DoesNotContain(longName, line);
            Assert.DoesNotContain(longJob.Substring(0, OtherColonists.MostJobCharacters + 1), line);
            Assert.Contains(longJob.Substring(0, OtherColonists.MostJobCharacters - 3), line);
        }

        [Fact]
        public void TheListIsCappedNearestFirstWithACountOfWhoWasLeftOut()
        {
            OtherColonist[] others = Enumerable.Range(1, OtherColonists.MostListed + 3)
                .Reverse()
                .Select(step => new OtherColonist("Colonist" + step, FromX + step, FromZ, "wandering"))
                .ToArray();

            string[] lines = Lines(others);

            Assert.Equal(OtherColonists.MostListed + 1, lines.Length);
            Assert.StartsWith("Colonist1 ", lines[0]);
            Assert.StartsWith("Colonist" + OtherColonists.MostListed + " ", lines[OtherColonists.MostListed - 1]);
            Assert.Contains("3", lines[^1]);
            Assert.DoesNotContain("Colonist", lines[^1]);
        }

        [Fact]
        public void AnotherColonistsLineNamesHowColdTheyStayComfortableInTheirGear()
        {
            string withComfort = Assert.Single(Lines(Olive() with { ComfortableDownToCelsius = -6 }));
            string withoutComfort = Assert.Single(Lines(Olive()));

            Assert.Contains("-6C", withComfort);
            Assert.Equal(withoutComfort.Split("; ").Length + 1, withComfort.Split("; ").Length);
        }

        [Fact]
        public void ThePerceptionListsTheOtherColonistsInTheirOwnBlock()
        {
            var facts = new ColonistFacts("Snorton", 16, FromX, FromZ, "hauling steel", Array.Empty<NeedReading>())
            {
                OtherColonists = new[] { Olive(), new OtherColonist("Duke", 70, 95, "sleeping") },
            };

            string[] lines = PerceptionText.Format(facts).Replace("\r", "").Split('\n');
            int header = Array.FindIndex(lines, line => line.StartsWith("Other colonists"));
            string[] block = lines.Skip(header + 1).TakeWhile(line => line.StartsWith("  ")).ToArray();

            Assert.True(header >= 0);
            Assert.Equal(2, block.Length);
            Assert.Contains(block, line => line.Contains("Olive"));
            Assert.Contains(block, line => line.Contains("Duke"));
        }
    }
}
