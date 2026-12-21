using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class CareRulesTests
    {
        private static readonly PatientFacts DownedBo = new PatientFacts("Bo", IsYou: false) { Downed = true, NeedsTending = true };
        private static readonly CarerFacts AbleCarer = new CarerFacts();

        [Fact]
        public void ADownedColonistWhoCanBeReachedIsCarriedToTheBedNamedWithItsCell()
        {
            Assert.Null(CareRules.RescueRefusal(DownedBo, AbleCarer));

            string rescuing = CareRules.Rescuing(DownedBo, new BedReading(120, 131, Medical: false));

            Assert.Contains("Bo", rescuing);
            Assert.Contains("(120,131)", rescuing);
            Assert.DoesNotContain("medical", rescuing);
            Assert.Contains("medical bed", CareRules.Rescuing(DownedBo, new BedReading(120, 131, Medical: true)));
        }

        [Fact]
        public void HostilesNearThePatientAreNamedAsARiskOfTheRescue()
        {
            string rescuing = CareRules.Rescuing(DownedBo with { HostilesNear = true }, new BedReading(120, 131, Medical: false));

            Assert.Contains("hostiles", rescuing);
            Assert.Contains(CareRules.HostilesNearCells.ToString(), rescuing);
            Assert.DoesNotContain("hostiles", CareRules.Rescuing(DownedBo, new BedReading(120, 131, Medical: false)));
        }

        [Fact]
        public void EachRescueRefusalNamesItsCause()
        {
            Assert.Contains("yourself", CareRules.RescueRefusal(DownedBo with { IsYou = true }, AbleCarer));
            Assert.Contains("Bo is not downed", CareRules.RescueRefusal(DownedBo with { Downed = false }, AbleCarer));
            Assert.Contains("Bo is already in a bed", CareRules.RescueRefusal(DownedBo with { InBed = true }, AbleCarer));
            Assert.Contains("hands", CareRules.RescueRefusal(DownedBo, AbleCarer with { CanManipulate = false }));
            Assert.Contains("cannot reach Bo", CareRules.RescueRefusal(DownedBo with { Reachable = false }, AbleCarer));
            Assert.Contains("already carrying or tending Bo", CareRules.RescueRefusal(DownedBo with { ClaimedByOther = true }, AbleCarer));
            Assert.Contains("no free bed for Bo", CareRules.NoFreeBed("Bo"));
            Assert.Contains("sleeping spot", CareRules.NoFreeBed("Bo"));
        }

        [Fact]
        public void EachTendRefusalNamesItsCause()
        {
            Assert.Contains("Bo's medical care is set to no care", CareRules.TendRefusal(DownedBo with { NoMedicalCare = true }, AbleCarer));
            Assert.Contains("Bo has nothing that needs tending", CareRules.TendRefusal(DownedBo with { NeedsTending = false }, AbleCarer));
            Assert.Contains("mental break", CareRules.TendRefusal(DownedBo with { InMentalBreak = true }, AbleCarer));
            Assert.Contains("Doctor", CareRules.TendRefusal(DownedBo, AbleCarer with { DoctorWorkDisabled = true }));
            Assert.Contains("hands", CareRules.TendRefusal(DownedBo, AbleCarer with { CanManipulate = false }));
            Assert.Contains("cannot reach Bo", CareRules.TendRefusal(DownedBo with { Reachable = false }, AbleCarer));
            Assert.Contains("already carrying or tending Bo", CareRules.TendRefusal(DownedBo with { ClaimedByOther = true }, AbleCarer));
        }

        [Fact]
        public void TendingYourselfSpeaksToYouAndNeedsSelfTendOn()
        {
            PatientFacts you = new PatientFacts("Ann", IsYou: true) { NeedsTending = true };

            Assert.Null(CareRules.TendRefusal(you, AbleCarer));
            Assert.Contains("self-tend", CareRules.TendRefusal(you, AbleCarer with { SelfTendOff = true }));
            Assert.Null(CareRules.TendRefusal(DownedBo, AbleCarer with { SelfTendOff = true }));
            Assert.Contains("you have nothing", CareRules.TendRefusal(you with { NeedsTending = false }, AbleCarer));
            Assert.Contains("your medical care", CareRules.TendRefusal(you with { NoMedicalCare = true }, AbleCarer));
            Assert.Contains("tending yourself", CareRules.Tending(you, "herbal medicine", careAllowsMedicine: true));
        }

        [Fact]
        public void TendingNamesTheMedicineOrWhyThereIsNone()
        {
            Assert.Equal("tending Bo with herbal medicine", CareRules.Tending(DownedBo, "herbal medicine", careAllowsMedicine: true));
            Assert.Contains("none is within reach", CareRules.Tending(DownedBo, "", careAllowsMedicine: true));
            Assert.Contains("Bo's medical care allows none", CareRules.Tending(DownedBo, "", careAllowsMedicine: false));
        }

        [Fact]
        public void AColonistCarriedByAnotherNamesTheCarrierAndAHostileCarrierIsToBeAttacked()
        {
            PatientFacts carriedByCy = DownedBo with { Carrier = new CarriedByFriend("Cy") };
            PatientFacts carriedByGray = DownedBo with { Carrier = new CarriedByHostile("Gray") };

            Assert.Contains("Cy is already carrying Bo", CareRules.RescueRefusal(carriedByCy, AbleCarer));
            Assert.Contains("Cy is carrying Bo", CareRules.TendRefusal(carriedByCy, AbleCarer));
            foreach (string? refusal in new[] { CareRules.RescueRefusal(carriedByGray, AbleCarer), CareRules.TendRefusal(carriedByGray, AbleCarer) })
            {
                Assert.Contains("hostile Gray is carrying Bo away", refusal);
                Assert.Contains("attack Gray", refusal);
            }
        }

        [Fact]
        public void AskedAgainWhileCarryingThePatientTheRescueGoesOnAndTendingWaitsForTheBed()
        {
            PatientFacts carriedByYou = DownedBo with { Carrier = new CarriedByYou() };

            Assert.Null(CareRules.RescueRefusal(carriedByYou, AbleCarer));
            Assert.Contains("you are carrying Bo", CareRules.TendRefusal(carriedByYou, AbleCarer));
            Assert.Contains("already carrying Bo", CareRules.AlreadyCarrying("Bo"));
        }

        [Fact]
        public void AnUnknownNameListsTheColonistsOnTheMap()
        {
            string refusal = CareRules.NoColonistNamed("Zed", new[] { "Ann", "Bo" });

            Assert.Contains("Zed", refusal);
            Assert.Contains("Ann, Bo", refusal);
        }

        [Fact]
        public void ARescueGoesAheadExactlyWhenNoRescueCauseHolds()
        {
            foreach ((PatientFacts patient, CarerFacts carer) in EveryCase())
            {
                bool canGo = !patient.IsYou
                    && (patient.Carrier is CarriedByYou
                        || (patient.Carrier is NotCarried && patient.Downed && !patient.InBed && carer.CanManipulate && patient.Reachable && !patient.ClaimedByOther));
                Assert.Equal(canGo, CareRules.RescueRefusal(patient, carer) == null);
            }
        }

        [Fact]
        public void TendingGoesAheadExactlyWhenNoTendCauseHolds()
        {
            foreach ((PatientFacts patient, CarerFacts carer) in EveryCase())
            {
                bool canGo = patient.Carrier is NotCarried && !patient.NoMedicalCare && patient.NeedsTending && (patient.IsYou || !patient.InMentalBreak) && !carer.DoctorWorkDisabled
                    && carer.CanManipulate && !(patient.IsYou && carer.SelfTendOff) && patient.Reachable && !patient.ClaimedByOther;
                Assert.Equal(canGo, CareRules.TendRefusal(patient, carer) == null);
            }
        }

        private static readonly PatientCarrier[] EveryCarrier = { new NotCarried(), new CarriedByYou(), new CarriedByFriend("Cy"), new CarriedByHostile("Gray") };

        private static IEnumerable<(PatientFacts, CarerFacts)> EveryCase()
        {
            const int facts = 12;
            foreach (PatientCarrier carrier in EveryCarrier)
            for (int bits = 0; bits < 1 << facts; bits++)
            {
                bool Bit(int index) => (bits & (1 << index)) != 0;
                var patient = new PatientFacts("Bo", Bit(0))
                {
                    Downed = Bit(1),
                    InBed = Bit(2),
                    NeedsTending = Bit(3),
                    NoMedicalCare = Bit(4),
                    InMentalBreak = Bit(5),
                    Reachable = Bit(6),
                    ClaimedByOther = Bit(7),
                    HostilesNear = Bit(8),
                    Carrier = carrier,
                };
                var carer = new CarerFacts { CanManipulate = Bit(9), DoctorWorkDisabled = Bit(10), SelfTendOff = Bit(11) };
                yield return (patient, carer);
            }
        }
    }
}
