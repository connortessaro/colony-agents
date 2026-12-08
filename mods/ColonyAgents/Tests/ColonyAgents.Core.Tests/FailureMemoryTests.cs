using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class FailureMemoryTests
    {
        private const string NoFood = "there is no food you can reach";

        [Fact]
        public void RefusalsOfTheSameActionAreCountedWithTheLatestReasonAndTick()
        {
            var failures = new FailureMemory();

            for (int time = 1; time <= 9; time++)
                failures.Remember("eat", time < 9 ? "you are not hungry" : NoFood, time * 100);

            RememberedFailure only = Assert.Single(failures.Current(1000));
            Assert.Equal(new RememberedFailure("eat", NoFood, 9, 900), only);
        }

        [Fact]
        public void DifferentActionsAreCountedApartOldestFirst()
        {
            var failures = new FailureMemory();

            failures.Remember("eat", NoFood, 100);
            failures.Remember("hunt Hare", "you have no ranged weapon", 200);
            failures.Remember("eat", NoFood, 300);

            Assert.Equal(new[]
            {
                new RememberedFailure("hunt Hare", "you have no ranged weapon", 1, 200),
                new RememberedFailure("eat", NoFood, 2, 300),
            }, failures.Current(300));
        }

        [Fact]
        public void ARefusalIsForgottenOneInGameDayAfterItLastHappened()
        {
            var failures = new FailureMemory();
            failures.Remember("eat", NoFood, 1000);

            Assert.Single(failures.Current(1000 + 60_000 - 1));
            Assert.Empty(failures.Current(1000 + 60_000));
        }

        [Fact]
        public void ARefusalAfterTheOldOneExpiredStartsCountingAgain()
        {
            var failures = new FailureMemory();
            failures.Remember("eat", NoFood, 0);
            failures.Remember("eat", NoFood, 10);

            failures.Remember("eat", NoFood, 10 + 60_000);

            Assert.Equal(1, Assert.Single(failures.Current(10 + 60_000)).Count);
        }

        [Fact]
        public void AnActionThatWorksIsForgotten()
        {
            var failures = new FailureMemory();
            failures.Remember("eat", NoFood, 100);
            failures.Remember("rest", "you are not tired", 100);

            failures.Forget("eat");

            Assert.Equal("rest", Assert.Single(failures.Current(100)).Action);
        }

        [Fact]
        public void OnlyTheEightLatestDifferentRefusalsAreKept()
        {
            var failures = new FailureMemory();

            for (int number = 1; number <= 10; number++)
                failures.Remember("goto " + number + " 0", "you cannot reach it", number);

            Assert.Equal(8, failures.Current(10).Count);
            Assert.Equal("goto 3 0", failures.Current(10)[0].Action);
        }

        [Fact]
        public void TheMemorySurvivesASaveAndLoad()
        {
            var before = new FailureMemory();
            before.Remember("eat", NoFood, 100);
            before.Remember("eat", NoFood, 200);
            before.Remember("hunt Hare", "you have no ranged weapon", 300);
            var after = new FailureMemory();

            after.AddSaved(before.All);

            Assert.Equal(before.Current(300), after.Current(300));
            after.Remember("eat", NoFood, 400);
            Assert.Equal(3, after.Current(400)[^1].Count);
        }

        [Fact]
        public void SavedRefusalsWithACountBelowOneCountOnce()
        {
            var failures = new FailureMemory();

            failures.AddSaved(new[] { new RememberedFailure("eat", NoFood, 0, 100) });

            Assert.Equal(1, Assert.Single(failures.Current(100)).Count);
        }

        [Fact]
        public void RememberedTextIsCleanedAndCut()
        {
            var failures = new FailureMemory();

            failures.Remember("eat\u0001" + new string('a', 1000), "no\u0002 food" + new string('b', 1000), 100);

            RememberedFailure only = Assert.Single(failures.Current(100));
            Assert.False(only.Action.Contains('\u0001'));
            Assert.False(only.Reason.Contains('\u0002'));
            Assert.Equal(RecentDecisions.MostActionCharacters, only.Action.Length);
            Assert.Equal(RecentDecisions.MostResultCharacters, only.Reason.Length);
        }
    }
}
