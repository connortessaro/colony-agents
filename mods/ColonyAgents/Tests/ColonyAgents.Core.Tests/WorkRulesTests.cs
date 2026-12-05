using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class WorkRulesTests
    {
        private static WorkFacts Cooking(int priority, int priorityBefore) => new WorkFacts(
            Colonist: "Anna", WorkType: "Cooking", Priority: priority, PriorityBefore: priorityBefore, CannotDo: false, ManualPriorities: true);

        [Fact]
        public void WorkTypeNamesMatchWhateverTheCaseOrSpaces()
        {
            Assert.True(NameMatching.Same("plant cutting", "PlantCutting"));
            Assert.True(NameMatching.Same("COOKING", "Cooking"));
            Assert.False(NameMatching.Same("cook", "Cooking"));
            Assert.False(NameMatching.Same("", ""));
        }

        [Fact]
        public void UnknownWorkTypeIsRefusedWithTheKnownOnes()
        {
            Assert.Equal("there is no work type \"farming\". Work types: Cooking, Growing, PlantCutting",
                WorkRules.UnknownWorkType("farming", new[] { "Cooking", "Growing", "PlantCutting" }));
        }

        [Fact]
        public void ColonistWhoCannotDoTheWorkIsRefused()
        {
            Assert.Equal("Anna cannot do Cooking work", WorkRules.Refusal(Cooking(1, 0) with { CannotDo = true }));
            Assert.Null(WorkRules.Refusal(Cooking(1, 0)));
        }

        [Fact]
        public void DoneTextSaysWhatChanged()
        {
            Assert.Equal("set Anna's Cooking work to priority 1", WorkRules.Done(Cooking(1, 3)));
            Assert.Equal("turned on Anna's Cooking work at priority 2", WorkRules.Done(Cooking(2, 0)));
            Assert.Equal("turned Anna's Cooking work off", WorkRules.Done(Cooking(0, 3)));
            Assert.Equal("Anna's Cooking work is already priority 3", WorkRules.Done(Cooking(3, 3)));
            Assert.Equal("Anna's Cooking work is already off", WorkRules.Done(Cooking(0, 0)));
        }

        [Fact]
        public void DoneTextWarnsWhenManualPrioritiesAreOff()
        {
            Assert.Equal("turned on Anna's Cooking work at priority 3; manual priorities are off in this game, so all work that is on runs at priority 3",
                WorkRules.Done(Cooking(3, 0) with { ManualPriorities = false }));
            Assert.Equal("turned Anna's Cooking work off", WorkRules.Done(Cooking(0, 3) with { ManualPriorities = false }));
        }

        [Theory]
        [InlineData(1, false, true)]
        [InlineData(2, false, true)]
        [InlineData(4, false, true)]
        [InlineData(3, false, false)]
        [InlineData(0, false, false)]
        [InlineData(1, true, false)]
        public void APriorityThatNeedsNumbersTurnsOnManualPriorities(int priority, bool manualPriorities, bool turnsOn)
        {
            Assert.Equal(turnsOn, WorkRules.TurnsOnManualPriorities(Cooking(priority, 3) with { ManualPriorities = manualPriorities }));
        }

        [Fact]
        public void TheModelLearnsThatManualPrioritiesWereTurnedOn()
        {
            string done = WorkRules.Done(Cooking(1, 3) with { ManualPriorities = false });

            Assert.Contains("turned on manual priorities", done);
            Assert.DoesNotContain("manual priorities are off", done);
        }
    }
}
