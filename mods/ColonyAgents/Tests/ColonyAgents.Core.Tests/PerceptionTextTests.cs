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
                "You", "You", "Backstory", "Traits", "Health", "Needs", "Thoughts", "Skills", "Relationships", "Other", "Gear", "In",
                "What", "Time", "Weather", "Stock", "Nearest", "Nearest", "Nearest", "Buildings", "Blueprints", "Designations", "Zones", "Recipes", "Bills", "Your", "Alerts",
            }, headers);
        }
    }
}
