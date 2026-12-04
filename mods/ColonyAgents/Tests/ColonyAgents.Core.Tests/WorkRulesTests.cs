using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class WorkRulesTests
    {
        private static WorkFacts Cooking(int priority, int priorityBefore) => new WorkFacts(
            WorkType: "Cooking", Priority: priority, PriorityBefore: priorityBefore, CannotDo: false, ManualPriorities: true);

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
            Assert.Equal("you are incapable of Cooking work", WorkRules.Refusal(Cooking(1, 0) with { CannotDo = true }));
            Assert.Null(WorkRules.Refusal(Cooking(1, 0)));
        }

        [Fact]
        public void DoneTextSaysWhatChanged()
        {
            Assert.Equal("set your Cooking work to priority 1", WorkRules.Done(Cooking(1, 3)));
            Assert.Equal("turned on your Cooking work at priority 2", WorkRules.Done(Cooking(2, 0)));
            Assert.Equal("turned your Cooking work off", WorkRules.Done(Cooking(0, 3)));
            Assert.Equal("your Cooking work is already priority 3", WorkRules.Done(Cooking(3, 3)));
            Assert.Equal("your Cooking work is already off", WorkRules.Done(Cooking(0, 0)));
        }

        [Fact]
        public void DoneTextWarnsWhenManualPrioritiesAreOff()
        {
            Assert.Equal("set your Cooking work to priority 1; manual priorities are off in this game, so all work that is on runs at priority 3",
                WorkRules.Done(Cooking(1, 3) with { ManualPriorities = false }));
            Assert.Equal("turned your Cooking work off", WorkRules.Done(Cooking(0, 3) with { ManualPriorities = false }));
        }
    }
}
