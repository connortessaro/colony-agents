using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class TendToolTests
    {
        private static readonly PatientFacts Anna = new PatientFacts("Anna") { NeedsTending = true };
        private static readonly CarerFacts Shad = new CarerFacts("Shad") { MedicineSkill = 3, CellsAway = 4 };
        private static readonly CarerFacts Stanley = new CarerFacts("Stanley") { MedicineSkill = 9, CellsAway = 20 };

        [Fact]
        public void AToolCallNamesThePatientAndMayNameTheDoctor()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("tend", @"{""patient"":""Anna""}"), ToolSets.Overseer, out ColonistAction? anyone, out string error), error);
            Assert.Equal(new TendColonist("Anna", ""), anyone);
            Assert.True(ToolCallAction.TryMake(new ToolCall("tend", @"{""patient"":""Anna"",""doctor"":""Stanley""}"), ToolSets.Overseer, out ColonistAction? named, out error), error);
            Assert.Equal(new TendColonist("Anna", "Stanley"), named);
        }

        [Theory]
        [InlineData("tend Anna", "")]
        [InlineData("tend Anna Stanley", "Stanley")]
        public void TheHotkeyLineReadsTheSameOrder(string line, string doctor)
        {
            Assert.True(ActionText.TryParse(line, out ColonistAction? action, out string error), error);
            Assert.Equal(new TendColonist("Anna", doctor), action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
        }

        [Fact]
        public void APatientWithNothingToTendIsRefusedWithTheCause()
        {
            Assert.Null(CareRules.TendRefusal(Anna));
            Assert.Contains("nothing that needs tending", CareRules.TendRefusal(Anna with { NeedsTending = false }));
            Assert.Contains("no care", CareRules.TendRefusal(Anna with { NoMedicalCare = true }));
            Assert.Contains("mental break", CareRules.TendRefusal(Anna with { InMentalBreak = true }));
        }

        [Fact]
        public void ADoctorWhoCannotTendIsGivenTheCause()
        {
            Assert.Null(CareRules.WhyCannotTend(Shad, "Anna"));
            Assert.Contains("Doctor work", CareRules.WhyCannotTend(Shad with { DoctorWorkDisabled = true }, "Anna"));
            Assert.Contains("down", CareRules.WhyCannotTend(Shad with { Downed = true }, "Anna"));
            Assert.Contains("mental break", CareRules.WhyCannotTend(Shad with { InMentalState = true }, "Anna"));
            Assert.Contains("cannot reach Anna", CareRules.WhyCannotTend(Shad with { CanReachPatient = false }, "Anna"));
            Assert.Contains("self-tend", CareRules.WhyCannotTend(Shad with { IsPatient = true, SelfTendOff = true }, "Shad"));
        }

        [Fact]
        public void WithNoDoctorNamedTheBestAbleDoctorGoesAndThePatientIsNotTheirOwnDoctor()
        {
            Assert.Equal("Stanley", CareRules.BestDoctor(new[] { Shad, Stanley }, "Anna")!.Name);
            Assert.Equal("Shad", CareRules.BestDoctor(new[] { Shad, Stanley with { DoctorWorkDisabled = true } }, "Anna")!.Name);
            Assert.Equal("Shad", CareRules.BestDoctor(new[] { Shad, Stanley with { IsPatient = true } }, "Stanley")!.Name);
        }

        [Fact]
        public void AmongEquallySkilledDoctorsTheNearestGoes()
        {
            Assert.Equal("Shad", CareRules.BestDoctor(new[] { Stanley with { MedicineSkill = 3 }, Shad }, "Anna")!.Name);
        }

        [Fact]
        public void WhenNobodyCanTendEachColonistsCauseIsGiven()
        {
            var carers = new[] { Shad with { DoctorWorkDisabled = true }, Stanley with { Downed = true } };

            Assert.Null(CareRules.BestDoctor(carers, "Anna"));
            Refused refused = CareRules.NobodyCanTend(carers, "Anna");
            Assert.Contains("Shad", refused.Reason);
            Assert.Contains("Doctor work", refused.Reason);
            Assert.Contains("Stanley", refused.Reason);
            Assert.Contains("down", refused.Reason);
        }

        [Fact]
        public void TheResultNamesTheDoctorTheirSkillAndTheMedicine()
        {
            Done done = CareRules.Tending("Stanley", 9, "Anna", "herbal medicine", careAllowsMedicine: true);

            Assert.Contains("Stanley", done.Description);
            Assert.Contains("9", done.Description);
            Assert.Contains("Anna", done.Description);
            Assert.Contains("herbal medicine", done.Description);
        }

        [Fact]
        public void TheResultSaysWhyThereIsNoMedicine()
        {
            Assert.Contains("within reach", CareRules.Tending("Stanley", 9, "Anna", "", careAllowsMedicine: true).Description);
            Assert.Contains("medical care", CareRules.Tending("Stanley", 9, "Anna", "", careAllowsMedicine: false).Description);
        }
    }
}
