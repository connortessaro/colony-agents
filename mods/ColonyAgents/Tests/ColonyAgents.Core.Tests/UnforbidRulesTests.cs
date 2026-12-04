using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class UnforbidRulesTests
    {
        private static readonly ForbiddenStack Meals = new ForbiddenStack("simple meal", 10, IsMeal: true) { Categories = new[] { "meals", "foods" } };
        private static readonly ForbiddenStack Steel = new ForbiddenStack("steel", 75, IsMeal: false) { Categories = new[] { "raw resources" } };
        private static readonly ForbiddenStack MoreMeals = new ForbiddenStack("simple meal", 4, IsMeal: true) { Categories = new[] { "meals", "foods" } };
        private static readonly ForbiddenStack Berries = new ForbiddenStack("berries", 20, IsMeal: false) { Categories = new[] { "raw food", "foods" } };

        private static readonly ForbiddenStack[] Forbidden = { Meals, Steel, MoreMeals, Berries };

        [Fact]
        public void EverythingUnforbidsEveryStackAndCountsTheMeals()
        {
            UnforbidThese plan = Assert.IsType<UnforbidThese>(UnforbidRules.Plan("everything", Forbidden));

            Assert.Equal(new[] { 0, 1, 2, 3 }, plan.Indexes);
            Assert.Contains("4 stacks", plan.Done);
            Assert.Contains("14 meals", plan.Done);
        }

        [Fact]
        public void ALabelUnforbidsOnlyStacksOfThatThing()
        {
            UnforbidThese plan = Assert.IsType<UnforbidThese>(UnforbidRules.Plan("Simple meal", Forbidden));

            Assert.Equal(new[] { 0, 2 }, plan.Indexes);
            Assert.Contains("2 stacks", plan.Done);
        }

        [Fact]
        public void ACategoryUnforbidsEveryStackInIt()
        {
            UnforbidThese plan = Assert.IsType<UnforbidThese>(UnforbidRules.Plan("foods", Forbidden));

            Assert.Equal(new[] { 0, 2, 3 }, plan.Indexes);
        }

        [Fact]
        public void ALabelNothingForbiddenHasIsRefusedWithWhatIsForbidden()
        {
            UnforbidRefused refused = Assert.IsType<UnforbidRefused>(UnforbidRules.Plan("plasteel", Forbidden));

            Assert.Contains("plasteel", refused.Reason);
            Assert.Contains("simple meal x14", refused.Reason);
            Assert.Contains("steel x75", refused.Reason);
        }

        [Fact]
        public void WithNothingForbiddenTheRefusalSaysSo()
        {
            UnforbidRefused refused = Assert.IsType<UnforbidRefused>(UnforbidRules.Plan("everything", Array.Empty<ForbiddenStack>()));

            Assert.Contains("nothing", refused.Reason);
        }
    }
}
