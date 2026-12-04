using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class MedicalTextTests
    {
        private static OverseenColonist Healthy => new OverseenColonist("Anna", 27, "hauling steel", FoodPercent: 64, MoodPercent: 51, HealthPercent: 100);

        private static string Message(OverseenColonist colonist, OverseerFacts? facts = null)
        {
            OverseerFacts withColonist = (facts ?? new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 0, 0)) with { Colonists = new[] { colonist } };
            return OverseerText.UserMessage(withColonist, new OverseerMemory("", Array.Empty<DecisionNote>()));
        }

        private static string HealthLine(string message)
        {
            foreach (string line in message.Split('\n'))
                if (line.TrimStart().StartsWith("Health:"))
                    return line;
            return "";
        }

        [Fact]
        public void AHealthyColonistGetsNoHealthLine()
        {
            Assert.Equal("", HealthLine(Message(Healthy)));
        }

        [Fact]
        public void AnInjuryShowsItsPartBleedingAndWhetherItNeedsTending()
        {
            var gunshot = new CareCondition("gunshot", "left leg") { BleedingPercentPerDay = 40, NeedsTending = true };

            string line = HealthLine(Message(Healthy with { Conditions = new[] { gunshot } }));

            Assert.Contains("gunshot", line);
            Assert.Contains("left leg", line);
            Assert.Contains("40%", line);
            Assert.Contains("needs tending", line);
        }

        [Fact]
        public void ATendedInjurySaysItIsTended()
        {
            var cut = new CareCondition("cut", "torso") { Tended = true };

            string line = HealthLine(Message(Healthy with { Conditions = new[] { cut } }));

            Assert.Contains("tended", line);
            Assert.DoesNotContain("needs tending", line);
        }

        [Fact]
        public void ADiseaseShowsItsSeverityAgainstImmunity()
        {
            var flu = new CareCondition("flu (major)", "") { LethalPercent = 34, ImmunityPercent = 52 };
            var plague = new CareCondition("plague", "") { LethalPercent = 70, ImmunityPercent = 41 };

            string winning = HealthLine(Message(Healthy with { Conditions = new[] { flu } }));
            string losing = HealthLine(Message(Healthy with { Conditions = new[] { plague } }));

            Assert.Contains("34%", winning);
            Assert.Contains("52%", winning);
            Assert.Contains("ahead", winning);
            Assert.Contains("70%", losing);
            Assert.Contains("41%", losing);
            Assert.Contains("behind", losing);
        }

        [Fact]
        public void ADownedColonistSaysWhetherTheyLieInAMedicalBed()
        {
            string onTheGround = HealthLine(Message(Healthy with { Downed = true }));
            string inMedicalBed = HealthLine(Message(Healthy with { Downed = true, Bed = BedKind.Medical }));
            string inPlainBed = HealthLine(Message(Healthy with { Downed = true, Bed = BedKind.Plain }));

            Assert.Contains("downed", onTheGround);
            Assert.Contains("not in a bed", onTheGround);
            Assert.Contains("in a medical bed", inMedicalBed);
            Assert.Contains("not medical", inPlainBed);
        }

        [Fact]
        public void BleedingColonistSaysHowLongUntilTheyBleedToDeath()
        {
            var gunshot = new CareCondition("gunshot", "torso") { BleedingPercentPerDay = 120 };

            string line = HealthLine(Message(Healthy with { Conditions = new[] { gunshot }, HoursUntilBleedingOut = 9 }));

            Assert.Contains("9 hours", line);
        }

        [Fact]
        public void ManyWoundsAreCappedWithACountOfTheRest()
        {
            var cuts = new CareCondition[MedicalText.MostConditionsShown + 3];
            for (int index = 0; index < cuts.Length; index++)
                cuts[index] = new CareCondition("cut", "part " + index);

            string line = HealthLine(Message(Healthy with { Conditions = cuts }));

            Assert.Contains("part " + (MedicalText.MostConditionsShown - 1), line);
            Assert.DoesNotContain("part " + MedicalText.MostConditionsShown, line);
            Assert.Contains("3 more", line);
        }

        [Fact]
        public void TheMessageCountsMedicineByKind()
        {
            var facts = new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 0, 0)
            {
                Medicine = new[] { new MaterialAmount("herbal medicine", 12), new MaterialAmount("medicine", 4) },
            };

            string message = Message(Healthy, facts);

            Assert.Contains("herbal medicine 12", message);
            Assert.Contains("medicine 4", message);
        }

        [Fact]
        public void TheMessageListsBedsByCellAndMarksMedicalOnes()
        {
            var facts = new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 0, 0)
            {
                Beds = new[] { new BedReading(10, 12, Medical: true), new BedReading(12, 12, Medical: false) },
            };

            string message = Message(Healthy, facts);

            Assert.Contains("(10,12) medical", message);
            Assert.Contains("(12,12)", message);
            Assert.DoesNotContain("(12,12) medical", message);
        }
    }
}
