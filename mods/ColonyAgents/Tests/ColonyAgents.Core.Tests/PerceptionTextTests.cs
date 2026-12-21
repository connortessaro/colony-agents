using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PerceptionTextTests
    {
        private static string[] Lines(string text)
        {
            return text.Replace("\r", "").TrimEnd('\n').Split('\n');
        }

        private static string[] Block(ColonistFacts facts, string headerStart)
        {
            string[] lines = Lines(PerceptionText.Format(facts));
            int header = Array.FindIndex(lines, line => line.StartsWith(headerStart));
            Assert.True(header >= 0, "no line starts with: " + headerStart);
            return lines.Skip(header + 1).TakeWhile(line => line.StartsWith("  ")).ToArray();
        }

        private static string HeaderLine(ColonistFacts facts, string headerStart)
        {
            return Lines(PerceptionText.Format(facts)).Single(line => line.StartsWith(headerStart));
        }

        private static ColonistFacts Snorton(params NeedReading[] needs)
        {
            return new ColonistFacts("Snorton", 16, 59, 95, "hauling steel", needs);
        }

        [Fact]
        public void FirstLineNamesTheColonistWithAgeAndCell()
        {
            string[] lines = Lines(PerceptionText.Format(Snorton()));

            Assert.Equal("You are Snorton, age 16, standing at cell (59,95).", lines[0]);
        }

        [Fact]
        public void SecondLineSaysWhatTheColonistIsDoing()
        {
            string[] lines = Lines(PerceptionText.Format(Snorton()));

            Assert.Equal("You are now: hauling steel", lines[1]);
        }

        [Theory]
        [InlineData("wandering.")]
        [InlineData("wandering")]
        public void AnIdleColonistsJobSaysTheyAreIdle(string report)
        {
            string doing = JobReports.Doing(report, JobState.Idle);

            Assert.StartsWith("wandering", doing);
            Assert.EndsWith("(idle)", doing);
            Assert.DoesNotContain(".", doing);
        }

        [Fact]
        public void ABusyColonistsJobIsTheGamesReport()
        {
            Assert.Equal("sowing potato plant.", JobReports.Doing("sowing potato plant.", JobState.Busy));
        }

        [Fact]
        public void ABurningColonistsJobSaysTheyAreOnFire()
        {
            string doing = JobReports.Doing(JobReports.GoingToWater, JobState.OnFire);

            Assert.StartsWith("on fire", doing);
            Assert.Contains("water", doing);
        }

        [Fact]
        public void ADraftedColonistIsToldSoRightAfterWhatItIsDoing()
        {
            string[] drafted = Lines(PerceptionText.Format(Snorton() with { Drafted = true }));
            string[] free = Lines(PerceptionText.Format(Snorton()));

            Assert.Equal("You are drafted.", drafted[2]);
            Assert.Equal(free.Length + 1, drafted.Length);
            Assert.DoesNotContain("You are drafted.", free);
        }

        [Fact]
        public void EveryNeedIsListedWithItsPercentInTheGivenOrder()
        {
            ColonistFacts facts = Snorton(
                new NeedReading("Mood", 30),
                new NeedReading("Food", 85),
                new NeedReading("Rest", 7));

            Assert.Equal(new[] { "  Mood 30%", "  Food 85%", "  Rest 7%" }, Block(facts, "Needs:"));
        }

        [Fact]
        public void TheMoodLineCarriesTheThreeBreakThresholdsAndOtherNeedsDoNot()
        {
            ColonistFacts facts = Snorton(
                new NeedReading("Mood", 29) { BreakThresholds = new MoodBreakThresholds(MinorPercent: 35, MajorPercent: 20, ExtremePercent: 5) },
                new NeedReading("Food", 85));

            string[] needs = Block(facts, "Needs:");

            Assert.StartsWith("  Mood 29%", needs[0]);
            Assert.Contains("35%", needs[0]);
            Assert.Contains("20%", needs[0]);
            Assert.Contains("5%", needs[0]);
            Assert.True(needs[0].IndexOf("35%") < needs[0].IndexOf("20%") && needs[0].IndexOf("20%") < needs[0].IndexOf(" 5%"));
            Assert.Equal("  Food 85%", needs[1]);
        }

        [Fact]
        public void ColonistWithNoNeedsGetsNoneUnderNeeds()
        {
            Assert.Equal(new[] { "  none" }, Block(Snorton(Array.Empty<NeedReading>()), "Needs:"));
        }

        [Fact]
        public void BackstoriesAndTraitsAreOneLineEach()
        {
            ColonistFacts facts = Snorton() with
            {
                Backstories = new[] { "Urbworld child", "Fashion designer" },
                Traits = new[] { "Brawler", "Nudist" },
            };

            string text = PerceptionText.Format(facts);

            Assert.Contains("Backstory: Urbworld child; Fashion designer\n", text.Replace("\r", ""));
            Assert.Contains("Traits: Brawler, Nudist\n", text.Replace("\r", ""));
        }

        [Fact]
        public void NoBackstoriesOrTraitsSaysNone()
        {
            string text = PerceptionText.Format(Snorton()).Replace("\r", "");

            Assert.Contains("Backstory: none\n", text);
            Assert.Contains("Traits: none\n", text);
        }

        [Fact]
        public void HealthHeaderShowsThePercent()
        {
            Assert.Equal("Health 62%:", HeaderLine(Snorton() with { HealthPercent = 62 }, "Health"));
        }

        [Fact]
        public void HealthyColonistHasNoConditions()
        {
            Assert.Equal(new[] { "  none" }, Block(Snorton(), "Health"));
        }

        [Fact]
        public void ConditionShowsBodyPartAndEveryFlagThatApplies()
        {
            ColonistFacts facts = Snorton() with
            {
                Conditions = new[]
                {
                    new ConditionReading("Gunshot", "left leg", "", true, true),
                    new ConditionReading("Infection", "torso", "serious", false, true),
                    new ConditionReading("Scar", "face", "", false, false),
                    new ConditionReading("Malnutrition", "", "mild", false, false),
                },
            };

            Assert.Equal(new[]
            {
                "  Gunshot (left leg): bleeding, needs tending",
                "  Infection (torso): serious, needs tending",
                "  Scar (face)",
                "  Malnutrition: mild",
            }, Block(facts, "Health"));
        }

        [Fact]
        public void IdenticalWoundsOnTheSamePartShareOneLineWithTheirCount()
        {
            ColonistFacts facts = Snorton() with
            {
                Conditions = Enumerable.Repeat(new ConditionReading("Bite (hare teeth)", "left leg", "damage 2", false, true), 15)
                    .Append(new ConditionReading("Bite (hare teeth)", "right arm", "damage 2", false, true))
                    .ToArray(),
            };

            string[] health = Block(facts, "Health");

            Assert.Equal(2, health.Length);
            Assert.Contains("x15", health[0]);
            Assert.Contains("left leg", health[0]);
            Assert.Contains("right arm", health[1]);
            Assert.DoesNotContain(" x", health[1]);
        }

        [Fact]
        public void AGroupOfWoundsBleedsWhenAnyOfThemBleeds()
        {
            ColonistFacts facts = Snorton() with
            {
                Conditions = new[]
                {
                    new ConditionReading("Cut", "torso", "damage 3", false, false),
                    new ConditionReading("Cut", "torso", "damage 5", true, true),
                },
            };

            string line = Assert.Single(Block(facts, "Health"));

            Assert.Contains("x2", line);
            Assert.Contains("bleeding", line);
            Assert.Contains("needs tending", line);
            Assert.DoesNotContain("damage 3", line);
            Assert.DoesNotContain("damage 5", line);
        }

        [Fact]
        public void ImpairedCapacitiesAreOneLineUnderHealth()
        {
            ColonistFacts facts = Snorton() with
            {
                ImpairedCapacities = new[] { new CapacityReading("Moving", 55), new CapacityReading("Manipulation", 80) },
            };

            Assert.Equal(new[] { "  none", "  Impaired: Moving 55%, Manipulation 80%" }, Block(facts, "Health"));
        }

        [Fact]
        public void ThoughtsShowSignedMoodEffectAndStackCount()
        {
            ColonistFacts facts = Snorton() with
            {
                Thoughts = new[]
                {
                    new ThoughtReading("Soaking wet", -8, 1),
                    new ThoughtReading("Ate without table", -3, 2),
                    new ThoughtReading("Fine meal", 5, 1),
                    new ThoughtReading("Neutral", 0, 1),
                },
            };

            Assert.Equal(new[]
            {
                "  -8 Soaking wet",
                "  -3 Ate without table (x2)",
                "  +5 Fine meal",
                "  0 Neutral",
            }, Block(facts, "Thoughts"));
        }

        [Fact]
        public void NoThoughtsSaysNone()
        {
            Assert.Equal(new[] { "  none" }, Block(Snorton(), "Thoughts"));
        }

        [Fact]
        public void SkillShowsLevelPassionAndWhatTheColonistCannotDo()
        {
            ColonistFacts facts = Snorton() with
            {
                Skills = new[]
                {
                    new SkillReading("Shooting", 8, "major passion", false),
                    new SkillReading("Cooking", 3, "", false),
                    new SkillReading("Violence", 0, "", true),
                },
            };

            Assert.Equal(new[]
            {
                "  Shooting 8, major passion",
                "  Cooking 3",
                "  Violence: cannot do",
            }, Block(facts, "Skills"));
        }

        [Fact]
        public void RelationshipShowsSignedOpinionAndKinship()
        {
            ColonistFacts facts = Snorton() with
            {
                Relationships = new[]
                {
                    new RelationReading("Olive", 12, "friend"),
                    new RelationReading("Duke", -20, ""),
                },
            };

            Assert.Equal(new[]
            {
                "  Olive: opinion +12, friend",
                "  Duke: opinion -20",
            }, Block(facts, "Relationships"));
        }

        [Fact]
        public void ARelativeWhoIsNotInTheColonyIsMarkedSoAndAColonistIsNot()
        {
            ColonistFacts facts = Snorton() with
            {
                Relationships = new[]
                {
                    new RelationReading("Olive", 12, "friend"),
                    new RelationReading("Marge", 30, "mother") { InColony = false },
                },
            };

            string[] relationships = Block(facts, "Relationships");

            Assert.DoesNotContain("not in the colony", relationships[0]);
            Assert.Contains("not in the colony", relationships[1]);
        }

        [Fact]
        public void AnOpinionShowsOnlyItsStrongestReason()
        {
            ColonistFacts facts = Snorton() with
            {
                Relationships = new[]
                {
                    new RelationReading("Duke", -7, "")
                    {
                        Reasons = new[] { new OpinionReason("Chitchat", 8), new OpinionReason("Insulted me", -15), new OpinionReason("Shared meal", 0) },
                    },
                    new RelationReading("Olive", 0, ""),
                },
            };

            string[] relationships = Block(facts, "Relationships");

            Assert.Contains("Insulted me -15", relationships[0]);
            Assert.DoesNotContain("Chitchat", relationships[0]);
            Assert.DoesNotContain("Shared meal", relationships[0]);
            Assert.Equal("  Olive: opinion +0", relationships[1]);
        }

        [Fact]
        public void GearShowsWhereEachItemIsAndHowMany()
        {
            ColonistFacts facts = Snorton() with
            {
                Gear = new[]
                {
                    new GearReading("holding", "Bow", 1),
                    new GearReading("wearing", "Tuque", 1),
                    new GearReading("carrying", "Simple meal", 3),
                },
            };

            Assert.Equal(new[]
            {
                "  holding Bow",
                "  wearing Tuque",
                "  carrying Simple meal x3",
            }, Block(facts, "Gear"));
        }

        [Fact]
        public void TheComfortableTemperatureInTheColonistsGearFollowsTheGear()
        {
            ColonistFacts facts = Snorton() with { Gear = new[] { new GearReading("wearing", "Parka", 1) }, Comfort = new ComfortRange(-31, 30) };

            string[] lines = Lines(PerceptionText.Format(facts));
            int gear = Array.FindIndex(lines, line => line.StartsWith("Gear"));
            string comfort = lines.Skip(gear + 1).First(line => !line.StartsWith("  "));

            Assert.Contains("-31C", comfort);
            Assert.Contains("30C", comfort);
            Assert.Equal(lines.Length - 1, Lines(PerceptionText.Format(facts with { Comfort = null })).Length);
        }

        [Fact]
        public void WhereTheColonistStandsSaysIndoorsOrOutdoorsAndHowWarmItIs()
        {
            string indoors = Lines(PerceptionText.Format(Snorton() with { Standing = new StandingInRoom(2, 9) })).Single(line => line.StartsWith("Where you stand"));
            string outdoors = Lines(PerceptionText.Format(Snorton() with { Standing = new StandingOutdoors(-15) })).Single(line => line.StartsWith("Where you stand"));

            Assert.Contains("indoors", indoors);
            Assert.Contains("9 cells", indoors);
            Assert.Contains("2C", indoors);
            Assert.Contains("outdoors", outdoors);
            Assert.Contains("-15C", outdoors);
        }

        [Fact]
        public void SightedThingShowsKindCellAndDistanceFromTheColonist()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[]
                {
                    new SightedThing("colonist", "Olive", 1, 62, 99),
                    new SightedThing("item", "Steel", 40, 60, 95),
                    new SightedThing("building", "Campfire", 1, 59, 95),
                },
            };

            Assert.Equal(new[]
            {
                "  Olive (colonist) at (62,99), 5 cells away",
                "  Steel x40 (item) at (60,95), 1 cell away",
                "  Campfire (building) at (59,95), on your cell",
            }, Block(facts, "In sight"));
        }

        [Fact]
        public void ASightedLabelWithColorTagsIsShownWithoutTheTags()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[]
                {
                    new SightedThing("colonist", "Anna<color=#999999FF>, Healer</color>", 1, 62, 99),
                },
            };

            string[] sight = Block(facts, "In sight");

            Assert.StartsWith("Anna, Healer (colonist) at", sight[0].Trim());
            Assert.DoesNotContain(sight, line => line.Contains("<"));
        }

        [Fact]
        public void ABuildingLabelThatEndsWithTheKindDoesNotSayTheKindTwice()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[] { new SightedThing("building", "Campfire (building)", 1, 61, 95) },
            };

            Assert.Equal(new[] { "  Campfire (building) at (61,95), 2 cells away" }, Block(facts, "In sight"));
        }

        [Fact]
        public void ABuildingLabelWithoutTheKindStillGetsIt()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[] { new SightedThing("building", "Campfire", 1, 61, 95) },
            };

            Assert.Equal(new[] { "  Campfire (building) at (61,95), 2 cells away" }, Block(facts, "In sight"));
        }

        [Fact]
        public void StoneChunksInSightAreLeftOutAndTakeNoPlaceInTheList()
        {
            SightedThing[] chunks = Enumerable.Range(1, PerceptionText.MostThingsInSight + 10)
                .Select(step => new SightedThing("item", "Sandstone chunk", 1, 59, 95 + step % 5) { StoneChunk = true })
                .ToArray();
            ColonistFacts facts = Snorton() with
            {
                InSight = chunks.Append(new SightedThing("building", "Campfire", 1, 70, 95)).ToArray(),
            };

            string line = Assert.Single(Block(facts, "In sight"));

            Assert.Contains("Campfire", line);
        }

        [Fact]
        public void InSightListsPeopleAndAnimalsFirstThenItemsThenTheRestNearestFirst()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[]
                {
                    new SightedThing("tree", "Oak tree", 1, 60, 95),
                    new SightedThing("item", "Steel far", 1, 69, 95),
                    new SightedThing("item", "Wood near", 1, 61, 95),
                    new SightedThing("animal", "Hare", 1, 70, 95),
                },
            };

            string[] labels = Block(facts, "In sight").Select(line => line.Trim().Split(" (")[0]).ToArray();

            Assert.Equal(new[] { "Hare", "Wood near", "Steel far", "Oak tree" }, labels);
        }

        [Fact]
        public void InSightIsCappedWithACountOfWhatWasLeftOut()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = Enumerable.Range(1, PerceptionText.MostThingsInSight + 7)
                    .Select(step => new SightedThing("item", "Thing " + step, 1, 59 + step % 12, 95))
                    .ToArray(),
            };

            string[] sight = Block(facts, "In sight");

            Assert.Equal(PerceptionText.MostThingsInSight + 1, sight.Length);
            Assert.Contains("7", sight[^1]);
            Assert.DoesNotContain("(item)", sight[^1]);
        }

        [Fact]
        public void AColonistInSightShowsItsJobAndItsWoundsGrouped()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[]
                {
                    new SightedThing("colonist", "Olive", 1, 62, 99)
                    {
                        Job = "cutting an oak tree",
                        Wounds = Enumerable.Repeat(new ConditionReading("Bite", "left leg", "damage 2", true, true), 3).ToArray(),
                    },
                },
            };

            string line = Assert.Single(Block(facts, "In sight"));

            Assert.Contains("cutting an oak tree", line);
            Assert.Contains("Bite (left leg) x3", line);
            Assert.Contains("bleeding", line);
        }

        [Fact]
        public void ThingsInSightWithOneKindLabelAndCountShareOneLine()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[]
                {
                    new SightedThing("item", "Packaged survival meal", 10, 61, 95),
                    new SightedThing("item", "Packaged survival meal", 10, 59, 97),
                    new SightedThing("item", "Packaged survival meal", 10, 59, 93),
                },
            };

            Assert.Equal(new[] { "  Packaged survival meal x10 (item) at (61,95), (59,97), (59,93), 2 cells away" }, Block(facts, "In sight"));
        }

        [Fact]
        public void AGroupWithDifferentDistancesRunsFromTheNearestToTheFarthest()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[]
                {
                    new SightedThing("item", "Steel", 75, 63, 95),
                    new SightedThing("item", "Steel", 75, 61, 95),
                    new SightedThing("item", "Steel", 75, 62, 95),
                },
            };

            Assert.Equal(new[] { "  Steel x75 (item) at (61,95), (62,95), (63,95), 2 to 4 cells away" }, Block(facts, "In sight"));
        }

        [Fact]
        public void OneThingOfAKindThatCanShareALineReadsAsBefore()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[]
                {
                    new SightedThing("item", "Steel", 40, 60, 95),
                    new SightedThing("building", "Wall", 1, 61, 95),
                    new SightedThing("tree", "Oak tree", 1, 59, 97),
                },
            };

            Assert.Equal(new[]
            {
                "  Steel x40 (item) at (60,95), 1 cell away",
                "  Wall (building) at (61,95), 2 cells away",
                "  Oak tree (tree) at (59,97), 2 cells away",
            }, Block(facts, "In sight"));
        }

        [Fact]
        public void ThingsWithDifferentCountsKeepSeparateLines()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[]
                {
                    new SightedThing("item", "Steel", 40, 60, 95),
                    new SightedThing("item", "Steel", 75, 61, 95),
                    new SightedThing("item", "Wood", 40, 62, 95),
                },
            };

            Assert.Equal(new[]
            {
                "  Steel x40 (item) at (60,95), 1 cell away",
                "  Steel x75 (item) at (61,95), 2 cells away",
                "  Wood x40 (item) at (62,95), 3 cells away",
            }, Block(facts, "In sight"));
        }

        [Fact]
        public void AnItemInStorageEndsItsLineWithInStorage()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[] { new SightedThing("item", "Steel", 75, 61, 95) { InStorage = true } },
            };

            Assert.Equal(new[] { "  Steel x75 (item) at (61,95), 2 cells away, in storage" }, Block(facts, "In sight"));
        }

        [Fact]
        public void AnItemNotInStorageReadsAsBefore()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[] { new SightedThing("item", "Steel", 75, 61, 95) },
            };

            Assert.Equal(new[] { "  Steel x75 (item) at (61,95), 2 cells away" }, Block(facts, "In sight"));
        }

        [Fact]
        public void ThingsInStorageAndThingsNotInStorageKeepSeparateLines()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[]
                {
                    new SightedThing("item", "Steel", 75, 60, 95),
                    new SightedThing("item", "Steel", 75, 61, 95) { InStorage = true },
                },
            };

            Assert.Equal(new[]
            {
                "  Steel x75 (item) at (60,95), 1 cell away",
                "  Steel x75 (item) at (61,95), 2 cells away, in storage",
            }, Block(facts, "In sight"));
        }

        [Fact]
        public void AGroupSitsWhereItsNearestThingSat()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[]
                {
                    new SightedThing("item", "Steel", 75, 63, 95),
                    new SightedThing("item", "Wood", 30, 61, 95),
                    new SightedThing("item", "Steel", 75, 60, 95),
                },
            };

            Assert.Equal(new[]
            {
                "  Steel x75 (item) at (60,95), (63,95), 1 to 4 cells away",
                "  Wood x30 (item) at (61,95), 2 cells away",
            }, Block(facts, "In sight"));
        }

        [Fact]
        public void ColonistsHostilesAnimalsAndVisitorsKeepOneLineEach()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[]
                {
                    new SightedThing("colonist", "Olive", 1, 60, 95),
                    new SightedThing("colonist", "Olive", 1, 61, 95),
                    new SightedThing("hostile", "Raider", 1, 59, 96),
                    new SightedThing("hostile", "Raider", 1, 59, 97),
                    new SightedThing("animal", "Hare", 1, 58, 95),
                    new SightedThing("animal", "Hare", 1, 57, 95),
                    new SightedThing("visitor", "Trader", 1, 59, 94),
                    new SightedThing("visitor", "Trader", 1, 59, 93),
                },
            };

            string[] sight = Block(facts, "In sight");

            Assert.Equal(8, sight.Length);
            Assert.Contains("  Olive (colonist) at (60,95), 1 cell away", sight);
            Assert.Contains("  Olive (colonist) at (61,95), 2 cells away", sight);
            Assert.Contains("  Raider (hostile) at (59,96), 1 cell away", sight);
            Assert.Contains("  Raider (hostile) at (59,97), 2 cells away", sight);
            Assert.Contains("  Hare (animal) at (58,95), 1 cell away", sight);
            Assert.Contains("  Hare (animal) at (57,95), 2 cells away", sight);
            Assert.Contains("  Trader (visitor) at (59,94), 1 cell away", sight);
            Assert.Contains("  Trader (visitor) at (59,93), 2 cells away", sight);
        }

        [Fact]
        public void TheThirtyNearestThingsAreChosenBeforeAnyAreGrouped()
        {
            SightedThing[] nearest = Enumerable.Range(1, PerceptionText.MostThingsInSight)
                .Select(step => new SightedThing("item", "Steel", 75, 59 + step, 95))
                .ToArray();
            ColonistFacts facts = Snorton() with
            {
                InSight = nearest.Append(new SightedThing("item", "Steel", 75, 90, 95)).ToArray(),
            };

            string[] sight = Block(facts, "In sight");

            Assert.Equal("  Steel x75 (item) at " + string.Join(", ", Enumerable.Range(60, PerceptionText.MostThingsInSight).Select(x => "(" + x + ",95)")) + ", 1 to " + PerceptionText.MostThingsInSight + " cells away", sight[0]);
            Assert.Equal(new[] { "  and 1 more" }, sight.Skip(1).ToArray());
        }

        [Fact]
        public void FiresShareOneLineAtTheTopOfInSightNearestFirst()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = new[]
                {
                    new SightedThing("colonist", "Olive", 1, 59, 97),
                    new SightedThing("fire", "Fire", 1, 62, 95),
                    new SightedThing("fire", "Fire", 1, 60, 95),
                },
            };

            string[] sight = Block(facts, "In sight");

            Assert.Equal(2, sight.Length);
            Assert.StartsWith("  Fire at (60,95), (62,95)", sight[0]);
            Assert.Contains("1 to 3 cells away", sight[0]);
            Assert.Contains("Olive", sight[1]);
        }

        [Fact]
        public void ManyFiresListTheNearestCellsAndCountTheRest()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = Enumerable.Range(1, FireRules.MostCellsListed + 7)
                    .Select(step => new SightedThing("fire", "Fire", 1, 59 + step, 95))
                    .ToArray(),
            };

            string fireLine = Block(facts, "In sight").Single();

            Assert.Contains("(60,95)", fireLine);
            Assert.Contains("(" + (59 + FireRules.MostCellsListed) + ",95)", fireLine);
            Assert.DoesNotContain("(" + (60 + FireRules.MostCellsListed) + ",95)", fireLine);
            Assert.Contains("7 more", fireLine);
        }

        [Fact]
        public void FiresTakeNoPlaceInTheCapOfThingsInSight()
        {
            ColonistFacts facts = Snorton() with
            {
                InSight = Enumerable.Range(1, PerceptionText.MostThingsInSight)
                    .Select(step => new SightedThing("item", "Thing " + step, 1, 59 + step % 12, 95))
                    .Concat(Enumerable.Range(1, 3).Select(step => new SightedThing("fire", "Fire", 1, 59, 95 + step)))
                    .ToArray(),
            };

            string[] sight = Block(facts, "In sight");

            Assert.Equal(PerceptionText.MostThingsInSight + 1, sight.Length);
            Assert.StartsWith("  Fire at", sight[0]);
            Assert.DoesNotContain(sight, line => line.Contains(" more") && !line.Contains("Fire"));
        }

        [Fact]
        public void NothingInSightSaysNone()
        {
            Assert.Equal(new[] { "  none" }, Block(Snorton(), "In sight"));
        }

        [Fact]
        public void SectionsComeInTheDocumentedOrder()
        {
            string[] headers = Lines(PerceptionText.Format(Snorton()))
                .Where(line => !line.StartsWith("  "))
                .Select(line => line.Split(':')[0].Split(' ')[0])
                .ToArray();

            Assert.Equal(new[]
            {
                "You", "You", "Backstory", "Traits", "Health", "Needs", "Thoughts", "Skills", "Relationships", "Other", "Gear", "In", "Time", "Weather",
            }, headers);
        }

        [Fact]
        public void TheColonistSeesTheTimeAndTheWeatherLast()
        {
            ColonistFacts facts = Snorton() with
            {
                Colony = new ColonyFacts
                {
                    Date = "5th of Aprimay, 5500",
                    Hour = 14,
                    Season = "spring",
                    DaysSinceLanding = 2,
                    Weather = "Clear",
                    OutdoorCelsius = 21,
                },
            };

            string[] lines = Lines(PerceptionText.Format(facts));

            Assert.StartsWith("Time: ", lines[^2]);
            Assert.Contains("5th of Aprimay, 5500", lines[^2]);
            Assert.Contains("hour 14", lines[^2]);
            Assert.Contains("spring", lines[^2]);
            Assert.StartsWith("Weather: ", lines[^1]);
            Assert.Contains("Clear", lines[^1]);
            Assert.Contains("21C", lines[^1]);
        }
    }
}
