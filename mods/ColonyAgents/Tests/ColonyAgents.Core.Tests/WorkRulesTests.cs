using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class WorkRulesTests
    {
        private static WorkFacts Cooking(int priority, int priorityBefore) => new WorkFacts(
            WorkType: "Cooking", Priority: priority, PriorityBefore: priorityBefore, CannotDo: false);

        [Fact]
        public void WorkTypeNamesMatchWhateverTheCaseOrSpaces()
        {
            Assert.True(NameMatching.Same("plant cutting", "PlantCutting"));
            Assert.True(NameMatching.Same("COOKING", "Cooking"));
            Assert.False(NameMatching.Same("cook", "Cooking"));
            Assert.False(NameMatching.Same("", ""));
        }

        [Fact]
        public void AnUnknownWorkTypeIsRefusedWithTheKnownOnes()
        {
            string refusal = WorkRules.UnknownWorkType("farming", new[] { "Cooking", "Growing", "PlantCutting" });

            Assert.Contains("\"farming\"", refusal);
            Assert.Contains("Cooking, Growing, PlantCutting", refusal);
        }

        [Fact]
        public void TheRefusalForWorkTheColonistIsIncapableOfNamesTheCauseAndTheWork()
        {
            string? refusal = WorkRules.Refusal(Cooking(1, 0) with { CannotDo = true });

            Assert.NotNull(refusal);
            Assert.Contains("incapable", refusal);
            Assert.Contains("Cooking", refusal);
            Assert.Null(WorkRules.Refusal(Cooking(1, 0)));
        }

        [Theory]
        [InlineData(1, 3, "3 to 1")]
        [InlineData(2, 0, "took up")]
        [InlineData(0, 3, "stopped")]
        [InlineData(3, 3, "already priority 3")]
        [InlineData(0, 0, "already do no")]
        public void TheResultSaysWhatChangedFromBeforeToAfter(int priority, int priorityBefore, string change)
        {
            string done = WorkRules.Done(Cooking(priority, priorityBefore));

            Assert.Contains("Cooking", done);
            Assert.Contains(change, done);
        }

        [Fact]
        public void APriorityIsZeroToFour()
        {
            Assert.True(WorkRules.IsPriority(0));
            Assert.True(WorkRules.IsPriority(WorkRules.LowestPriority));
            Assert.False(WorkRules.IsPriority(-1));
            Assert.False(WorkRules.IsPriority(WorkRules.LowestPriority + 1));
        }
    }
}
