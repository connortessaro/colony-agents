using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PrisonTextTests
    {
        private static OverseenColonist Warden => new OverseenColonist("Anna", 27, "hauling steel", 64, 51, 100)
        {
            Work = new[] { new WorkPriorityReading("Warden", 2, false), new WorkPriorityReading("Doctor", 1, false) },
        };

        private static OverseenColonist NoWarden => new OverseenColonist("Bob", 30, "mining", 64, 51, 100)
        {
            Work = new[] { new WorkPriorityReading("Warden", 0, false), new WorkPriorityReading("Doctor", 1, false) },
        };

        private static OverseenPrisoner Kowalski => new OverseenPrisoner("Kowalski", "pirate gunner", "Rough Pirates", "recruit")
        {
            Resistance = 14.2f,
            InPrisonRoom = true,
            Skills = new[] { new SkillReading("Shooting", 8, "", false), new SkillReading("Cooking", 2, "", false), new SkillReading("Mining", 5, "minor passion", false), new SkillReading("Melee", 6, "", false) },
        };

        private static OverseenPrisoner Ivy => new OverseenPrisoner("Ivy", "pirate", "Rough Pirates", "keep")
        {
            Recruitable = false,
            InPrisonRoom = false,
            Downed = true,
            Conditions = new[] { new CareCondition("gunshot", "torso") { NeedsTending = true } },
        };

        private static CaptureCandidate Jake => new CaptureCandidate("Jake", "pirate gunner", "Rough Pirates", 50, 30) { Hostile = true, Downed = true, HoursUntilBleedingOut = 4 };

        private static PrisonFacts TwoPrisoners => new PrisonFacts(new[] { Kowalski, Ivy }, new[] { Jake }, new[] { new PrisonBedReading(40, 22, "Kowalski"), new PrisonBedReading(41, 22, "") });

        private static string Message(PrisonFacts prison, params OverseenColonist[] colonists)
        {
            var facts = new OverseerFacts(colonists, new ColonyFacts(), 0, 0) { Prison = prison };
            return OverseerText.UserMessage(facts, new OverseerMemory(Array.Empty<DecisionNote>()));
        }

        private static string LineWith(string text, string part)
        {
            return text.Split('\n').First(line => line.Contains(part));
        }

        [Fact]
        public void WithNoPrisonersAndNoDownedHostilesThereIsNoPrisonSection()
        {
            Assert.Equal("", PrisonText.Section(PrisonFacts.None, new[] { Warden }));
            Assert.Equal("", PrisonText.Section(new PrisonFacts(Array.Empty<OverseenPrisoner>(), Array.Empty<CaptureCandidate>(), new[] { new PrisonBedReading(40, 22, "") }), new[] { Warden }));
            Assert.DoesNotContain("Kowalski", Message(PrisonFacts.None, Warden));
        }

        [Fact]
        public void EachPrisonerShowsResistanceRecruitabilityInteractionAndWhetherTheyAreSecure()
        {
            string section = PrisonText.Section(TwoPrisoners, new[] { Warden });

            string kowalski = LineWith(section, "Kowalski,");
            Assert.Contains("14.2", kowalski);
            Assert.Contains("recruit", kowalski);
            Assert.Contains("Rough Pirates", kowalski);
            Assert.DoesNotContain("not", kowalski);
            string ivy = LineWith(section, "Ivy,");
            Assert.Contains("unrecruitable", ivy);
            Assert.Contains("keep", ivy);
            Assert.Contains("not", ivy);
        }

        [Fact]
        public void APrisonersBestSkillsAndHealthAreShown()
        {
            string section = PrisonText.Section(TwoPrisoners, new[] { Warden });

            Assert.Contains("Shooting 8", section);
            Assert.DoesNotContain("Cooking", section);
            Assert.Contains("gunshot", section);
            Assert.Contains("needs tending", section);
        }

        [Fact]
        public void DownedHostilesShowTheirCellFactionAndTimeLeft()
        {
            string jake = LineWith(PrisonText.Section(TwoPrisoners, new[] { Warden }), "Jake");

            Assert.Contains("(50,30)", jake);
            Assert.Contains("Rough Pirates", jake);
            Assert.Contains("4 hours", jake);
        }

        [Fact]
        public void PrisonBedsShowWhoHasThem()
        {
            string beds = LineWith(PrisonText.Section(TwoPrisoners, new[] { Warden }), "(40,22)");

            Assert.Contains("Kowalski", beds);
            Assert.Contains("(41,22) free", beds);
        }

        [Fact]
        public void TheSectionSaysWhichColonistsDoWardenWork()
        {
            Assert.Contains("Anna", LineWith(PrisonText.Section(TwoPrisoners, new[] { Warden, NoWarden }), "Warden"));
            Assert.DoesNotContain("Bob", LineWith(PrisonText.Section(TwoPrisoners, new[] { Warden, NoWarden }), "Warden"));
            Assert.Contains("set_work", LineWith(PrisonText.Section(TwoPrisoners, new[] { NoWarden }), "Warden"));
        }

        [Fact]
        public void AOnlyDownedHostileStillShowsTheSection()
        {
            var onlyJake = new PrisonFacts(Array.Empty<OverseenPrisoner>(), new[] { Jake }, Array.Empty<PrisonBedReading>());

            string message = Message(onlyJake, Warden);
            Assert.Contains("Jake", message);
            Assert.Contains("prison_bed", LineWith(message, "Prison beds"));
        }

        [Fact]
        public void OnlyDownedCapturableHostilesAreListedForCapture()
        {
            Assert.True(PrisonRules.ShownForCapture(Jake));
            Assert.False(PrisonRules.ShownForCapture(Jake with { Downed = false }));
            Assert.False(PrisonRules.ShownForCapture(Jake with { Hostile = false }));
            Assert.False(PrisonRules.ShownForCapture(Jake with { CanBeCaptured = false }));
            Assert.False(PrisonRules.ShownForCapture(Jake with { IsPrisoner = true }));
        }

        [Fact]
        public void TheOverseerIsToldToCaptureKeepAPrisonAndRecruit()
        {
            Assert.Contains("capture", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("prison_bed", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("prisoner_interaction", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("Warden", OverseerText.SystemFor(ToolSets.Overseer));
        }
    }
}
