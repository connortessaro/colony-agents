using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class AnimalTextTests
    {
        private static OverseenColonist Handler => new OverseenColonist("Anna", 27, "hauling steel", 64, 51, 100)
        {
            Work = new[] { new WorkPriorityReading("Handling", 2, false) },
            Skills = new[] { new SkillReading("Animals", 6, "", false) },
        };

        private static OverseenColonist NoHandler => new OverseenColonist("Bob", 30, "mining", 64, 51, 100)
        {
            Work = new[] { new WorkPriorityReading("Handling", 0, false) },
            Skills = new[] { new SkillReading("Animals", 4, "", false) },
        };

        private static ColonyAnimal Muffalo(string name = "") => new ColonyAnimal(name, "muffalo", 40, 30) { Grazes = true, NeedsPen = true };

        private static AnimalFacts Herd => new AnimalFacts(
            new[]
            {
                Muffalo("Bessie") with { InPen = true, Hauls = true },
                Muffalo() with { InPen = true, Hungry = true },
                Muffalo() with { Wounded = true },
                new ColonyAnimal("Rex", "husky", 41, 31) { Fights = true },
            },
            Array.Empty<OtherAnimal>(),
            new[] { new PenReading("Pen 1", 45, 35, Enclosed: true) })
        {
            Hay = 120,
            Kibble = 0,
        };

        private static OtherAnimal Boomalope(int x, int z) => new OtherAnimal("boomalope", x, z) { Wildness = 0.25f, ManhunterChance = 0.1f, SkillNeeded = 3, GoodFor = new[] { "chemfuel" } };

        private static string LineWith(string text, string part)
        {
            return text.Split('\n').First(line => line.Contains(part));
        }

        private static string Message(AnimalFacts animals, params OverseenColonist[] colonists)
        {
            var facts = new OverseerFacts(colonists, new ColonyFacts(), 0, 0) { Animals = animals };
            return OverseerText.UserMessage(facts, new OverseerMemory(Array.Empty<DecisionNote>()));
        }

        [Fact]
        public void WithNoColonyAnimalsAndNothingTameableThereIsNoAnimalSection()
        {
            var untameable = new AnimalFacts(
                Array.Empty<ColonyAnimal>(),
                new[] { new OtherAnimal("thrumbo", 10, 10) { Wildness = 1f }, new OtherAnimal("husky", 12, 12) { Faction = "Rough Pirates" } },
                Array.Empty<PenReading>());

            Assert.Equal("", AnimalText.Section(AnimalFacts.None, new[] { Handler }));
            Assert.Equal("", AnimalText.Section(untameable, new[] { Handler }));
            Assert.DoesNotContain("Handling work", Message(AnimalFacts.None, Handler));
        }

        [Fact]
        public void ColonyAnimalsAreGroupedByKindWithHowManyAreHungryWoundedAndPenned()
        {
            string section = AnimalText.Section(Herd, new[] { Handler });

            string muffalo = LineWith(section, "muffalo");
            Assert.Contains("3", muffalo);
            Assert.Contains("1 hungry", muffalo);
            Assert.Contains("1 wounded", muffalo);
            Assert.Contains("2 in a pen", muffalo);
            Assert.Contains("1 outside", muffalo);
            Assert.Contains("Bessie", muffalo);
            string husky = LineWith(section, "husky");
            Assert.Contains("Rex", husky);
            Assert.DoesNotContain("pen", husky);
            Assert.DoesNotContain("hungry", husky);
        }

        [Fact]
        public void TrainedAnimalsAreNamedUnderWhatTheyDo()
        {
            string section = AnimalText.Section(Herd, new[] { Handler });

            Assert.Contains("haul", LineWith(section, "muffalo"));
            Assert.DoesNotContain("fight", LineWith(section, "muffalo"));
            Assert.Contains("fight", LineWith(section, "husky"));
        }

        [Fact]
        public void PensSayWhetherTheyAreClosedAndAMissingPenPointsToBuildPen()
        {
            var twoPens = Herd with { Pens = new[] { new PenReading("Pen 1", 45, 35, Enclosed: true), new PenReading("Pen 2", 60, 35, Enclosed: false) } };
            string withPens = AnimalText.Section(twoPens, new[] { Handler });
            string withoutPens = AnimalText.Section(Herd with { Pens = Array.Empty<PenReading>() }, new[] { Handler });

            Assert.DoesNotContain("not", LineWith(withPens, "Pen 1"));
            Assert.Contains("(45,35)", LineWith(withPens, "Pen 1"));
            Assert.Contains("not", LineWith(withPens, "Pen 2"));
            Assert.Contains("build_pen", withoutPens);
            Assert.DoesNotContain("build_pen", AnimalText.Section(Herd with { Owned = new[] { new ColonyAnimal("Rex", "husky", 41, 31) } }, new[] { Handler }));
        }

        [Fact]
        public void TheFeedLineCountsHayAndKibble()
        {
            string section = AnimalText.Section(Herd with { Kibble = 35 }, new[] { Handler });

            string feed = LineWith(section, "hay");
            Assert.Contains("120", feed);
            Assert.Contains("35 kibble", feed);
        }

        [Fact]
        public void TameableWildAnimalsAreGroupedByKindNearestFirstWithWildnessSkillAndManhunterChance()
        {
            var animals = new AnimalFacts(
                Array.Empty<ColonyAnimal>(),
                new[]
                {
                    Boomalope(60, 40),
                    new OtherAnimal("thrumbo", 70, 70) { Wildness = 1f },
                    new OtherAnimal("muffalo", 80, 40) { Wildness = 0.75f, SkillNeeded = 6, GoodFor = new[] { "milk", "wool" } },
                    new OtherAnimal("alpaca", 81, 41) { Wildness = 0.2f, Manhunter = true },
                    Boomalope(65, 45) with { MarkedToTame = true },
                    new OtherAnimal("husky", 62, 42) { Faction = "Rough Pirates" },
                },
                Array.Empty<PenReading>());

            string section = AnimalText.Section(animals, new[] { Handler });

            string boomalope = LineWith(section, "boomalope");
            Assert.Contains("2", boomalope);
            Assert.Contains("(60,40)", boomalope);
            Assert.Contains("25%", boomalope);
            Assert.Contains("10%", boomalope);
            Assert.Contains("manhunter", boomalope);
            Assert.Contains("3", boomalope);
            Assert.Contains("1 marked", boomalope);
            Assert.Contains("chemfuel", boomalope);
            string muffalo = LineWith(section, "muffalo");
            Assert.DoesNotContain("manhunter", muffalo);
            Assert.Contains("milk", muffalo);
            Assert.True(section.IndexOf("boomalope", StringComparison.Ordinal) < section.IndexOf("muffalo", StringComparison.Ordinal));
            Assert.DoesNotContain("thrumbo", section);
            Assert.DoesNotContain("husky", section);
            Assert.DoesNotContain("alpaca", section);
        }

        [Fact]
        public void KindsThatGiveSomethingComeBeforeKindsThatOnlyGiveMeat()
        {
            OtherAnimal[] rats = Enumerable.Range(0, AnimalText.MostKindsToTameShown)
                .Select(index => new OtherAnimal("rat " + index, 50 + index, 50) { Wildness = 0.5f })
                .ToArray();
            var animals = new AnimalFacts(Array.Empty<ColonyAnimal>(), rats.Append(Boomalope(90, 90)).ToArray(), Array.Empty<PenReading>());

            string section = AnimalText.Section(animals, new[] { Handler });

            Assert.Contains("boomalope", section);
            Assert.True(section.IndexOf("boomalope", StringComparison.Ordinal) < section.IndexOf("rat 0", StringComparison.Ordinal));
        }

        [Fact]
        public void TheHandlersLineNamesHandlersWithTheirSkillOrPointsToSetWork()
        {
            string withHandler = AnimalText.Section(Herd, new[] { Handler, NoHandler });
            string withoutHandler = AnimalText.Section(Herd, new[] { NoHandler });

            string handlers = LineWith(withHandler, "Handling");
            Assert.Contains("Anna", handlers);
            Assert.Contains("6", handlers);
            Assert.DoesNotContain("Bob", handlers);
            Assert.Contains("set_work", LineWith(withoutHandler, "Handling"));
        }

        [Fact]
        public void TheOverseerMessageCarriesTheAnimalSection()
        {
            string message = Message(Herd, Handler);

            Assert.Contains("Bessie", message);
            Assert.Contains("Pen 1", message);
        }
    }
}
