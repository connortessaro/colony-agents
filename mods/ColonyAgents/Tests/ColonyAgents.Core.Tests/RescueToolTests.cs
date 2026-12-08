using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class RescueToolTests
    {
        private static readonly PatientFacts Anna = new PatientFacts("Anna") { Downed = true };
        private static readonly CarerFacts Shad = new CarerFacts("Shad") { CellsAway = 12 };
        private static readonly CarerFacts Stanley = new CarerFacts("Stanley") { CellsAway = 5 };

        [Fact]
        public void AToolCallNamesThePatientAndMayNameTheRescuer()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("rescue", @"{""patient"":""Anna""}"), ToolSets.Overseer, out ColonistAction? anyone, out string error), error);
            Assert.Equal(new RescueColonist("Anna", ""), anyone);
            Assert.True(ToolCallAction.TryMake(new ToolCall("rescue", @"{""patient"":""Anna"",""rescuer"":""Shad""}"), ToolSets.Overseer, out ColonistAction? named, out error), error);
            Assert.Equal(new RescueColonist("Anna", "Shad"), named);
        }

        [Theory]
        [InlineData("rescue Anna", "")]
        [InlineData("rescue Anna Shad", "Shad")]
        public void TheHotkeyLineReadsTheSameOrder(string line, string rescuer)
        {
            Assert.True(ActionText.TryParse(line, out ColonistAction? action, out string error), error);
            Assert.Equal(new RescueColonist("Anna", rescuer), action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
        }

        [Fact]
        public void OnlyADownedColonistOutOfBedCanBeRescued()
        {
            Assert.Null(CareRules.RescueRefusal(Anna));
            Assert.Contains("not downed", CareRules.RescueRefusal(Anna with { Downed = false }));
            Assert.Contains("already in a bed", CareRules.RescueRefusal(Anna with { InBed = true }));
        }

        [Fact]
        public void ARescuerWhoCannotCarryThePatientIsGivenTheCause()
        {
            Assert.Null(CareRules.WhyCannotRescue(Shad, "Anna"));
            Assert.Contains("down", CareRules.WhyCannotRescue(Shad with { Downed = true }, "Anna"));
            Assert.Contains("mental break", CareRules.WhyCannotRescue(Shad with { InMentalState = true }, "Anna"));
            Assert.Contains("carry", CareRules.WhyCannotRescue(Shad with { CanManipulate = false }, "Anna"));
            Assert.Contains("cannot reach Anna", CareRules.WhyCannotRescue(Shad with { CanReachPatient = false }, "Anna"));
        }

        [Fact]
        public void WithNoRescuerNamedTheNearestAbleColonistGoes()
        {
            Assert.Equal("Stanley", CareRules.NearestRescuer(new[] { Shad, Stanley }, "Anna")!.Name);
            Assert.Equal("Shad", CareRules.NearestRescuer(new[] { Shad, Stanley with { CanReachPatient = false } }, "Anna")!.Name);
        }

        [Fact]
        public void WhenNobodyCanRescueEachColonistsCauseIsGiven()
        {
            var carers = new[] { Shad with { Downed = true }, Stanley with { CanReachPatient = false } };

            Assert.Null(CareRules.NearestRescuer(carers, "Anna"));
            Refused refused = CareRules.NobodyCanRescue(carers, "Anna");
            Assert.Contains("Shad", refused.Reason);
            Assert.Contains("down", refused.Reason);
            Assert.Contains("Stanley", refused.Reason);
            Assert.Contains("reach", refused.Reason);
        }

        [Fact]
        public void TheResultNamesTheRescuerThePatientAndTheBed()
        {
            Done done = CareRules.Rescuing("Shad", "Anna", new BedReading(100, 90, Medical: true), hostilesNearPatient: false);

            Assert.Contains("Shad", done.Description);
            Assert.Contains("Anna", done.Description);
            Assert.Contains("(100,90)", done.Description);
            Assert.Contains("medical", done.Description);
            Assert.DoesNotContain("hostile", done.Description);
        }

        [Fact]
        public void TheResultWarnsWhenHostilesAreNearThePatient()
        {
            Done done = CareRules.Rescuing("Shad", "Anna", new BedReading(100, 90, Medical: false), hostilesNearPatient: true);

            Assert.Contains("hostile", done.Description);
        }

        [Fact]
        public void NoFreeBedNamesThePatient()
        {
            Assert.Contains("Anna", CareRules.NoFreeBed("Anna"));
            Assert.Contains("no free bed", CareRules.NoFreeBed("Anna"));
        }
    }
}
