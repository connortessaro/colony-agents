using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PrisonerInteractionToolTests
    {
        private static OverseenPrisoner Kowalski => new OverseenPrisoner("Kowalski", "pirate gunner", "Rough Pirates", "keep") { Resistance = 14.2f };

        private static string RefusalFor(string interaction)
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("prisoner_interaction", @"{""prisoner"":""Kowalski"",""interaction"":""" + interaction + @"""}"), ToolSets.Overseer, out _, out string error));
            return error;
        }

        [Fact]
        public void AToolCallSetsOneOfFourInteractions()
        {
            foreach ((string word, PrisonerInteraction interaction) in new[]
            {
                ("recruit", PrisonerInteraction.Recruit),
                ("reduce_resistance", PrisonerInteraction.ReduceResistance),
                ("keep", PrisonerInteraction.Keep),
                ("release", PrisonerInteraction.Release),
            })
            {
                Assert.True(ToolCallAction.TryMake(new ToolCall("prisoner_interaction", @"{""prisoner"":""Kowalski"",""interaction"":""" + word + @"""}"), ToolSets.Overseer, out ColonistAction? action, out string error), error);
                Assert.Equal(new SetPrisonerInteraction("Kowalski", interaction), action);
            }
        }

        [Fact]
        public void ExecutionAndOrganHarvestAreRefusedNamingWhatWasAsked()
        {
            Assert.Contains("execut", RefusalFor("execute"));
            Assert.Contains("organ", RefusalFor("harvest_organs"));
        }

        [Fact]
        public void AnInteractionFromAnExpansionThatIsNotLoadedIsRefusedNamingTheExpansion()
        {
            Assert.Contains("Ideology", RefusalFor("enslave"));
            Assert.Contains("Ideology", RefusalFor("convert"));
            Assert.Contains("Biotech", RefusalFor("hemogen_farm"));
            Assert.Contains("Anomaly", RefusalFor("interrogate"));
        }

        [Fact]
        public void AnUnknownInteractionIsRefusedListingTheFour()
        {
            string refusal = RefusalFor("befriend");
            foreach (string word in new[] { "recruit", "reduce_resistance", "keep", "release" })
                Assert.Contains(word, refusal);
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameOrder()
        {
            Assert.True(ActionText.TryParse("prisoner_interaction recruit Kowalski", out ColonistAction? action, out _));
            Assert.Equal(new SetPrisonerInteraction("Kowalski", PrisonerInteraction.Recruit), action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
        }

        [Fact]
        public void ThePrisonerIsFoundByName()
        {
            var prisoners = new[] { Kowalski with { Name = "Ivy" }, Kowalski };

            Assert.True(PrisonRules.TryPickPrisoner("kowalski", prisoners, out int index, out _));
            Assert.Equal(1, index);
            Assert.False(PrisonRules.TryPickPrisoner("Bob", prisoners, out _, out string unknown));
            Assert.Contains("Bob", unknown);
            Assert.Contains("Ivy", unknown);
            Assert.False(PrisonRules.TryPickPrisoner("Bob", Array.Empty<OverseenPrisoner>(), out _, out string none));
            Assert.Contains("no prisoners", none);
        }

        [Fact]
        public void AnUnrecruitablePrisonerCannotBeSetToRecruitOrReduceResistance()
        {
            OverseenPrisoner unrecruitable = Kowalski with { Recruitable = false };

            Assert.IsType<Refused>(PrisonRules.SetInteraction(unrecruitable, PrisonerInteraction.Recruit, anyWarden: true));
            Assert.IsType<Refused>(PrisonRules.SetInteraction(unrecruitable, PrisonerInteraction.ReduceResistance, anyWarden: true));
            Assert.IsType<Done>(PrisonRules.SetInteraction(unrecruitable, PrisonerInteraction.Release, anyWarden: true));
        }

        [Fact]
        public void ReducingResistanceThatIsAlreadyGoneIsRefusedPointingToRecruit()
        {
            Refused refused = Assert.IsType<Refused>(PrisonRules.SetInteraction(Kowalski with { Resistance = 0f }, PrisonerInteraction.ReduceResistance, anyWarden: true));

            Assert.Contains("recruit", refused.Reason);
        }

        [Fact]
        public void WithNoWardenTheResultSaysNobodyWillDoIt()
        {
            Done withWarden = Assert.IsType<Done>(PrisonRules.SetInteraction(Kowalski, PrisonerInteraction.Recruit, anyWarden: true));
            Done withoutWarden = Assert.IsType<Done>(PrisonRules.SetInteraction(Kowalski, PrisonerInteraction.Recruit, anyWarden: false));

            Assert.Contains("Kowalski", withWarden.Description);
            Assert.DoesNotContain("Warden", withWarden.Description);
            Assert.Contains("Warden", withoutWarden.Description);
            Assert.Contains("set_work", withoutWarden.Description);
        }
    }
}
