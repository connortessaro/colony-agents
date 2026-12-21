using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class FireRulesTests
    {
        private static readonly FireStart Start = new FireStart(new FireCell(31, 42), 7);
        private static readonly FireSearch Found = new FireFound(30, 40, Start);
        private static readonly FirefighterFacts Able = new FirefighterFacts();

        [Fact]
        public void AnAbleFirefighterNearAReachableFireGoesAhead()
        {
            Assert.Null(FireRules.Refusal(Found, Able));
        }

        [Fact]
        public void EachRefusalNamesItsCause()
        {
            Assert.Contains("incapable of firefighting", FireRules.Refusal(Found, Able with { FirefightingDisabled = true }));
            Assert.Contains("hands", FireRules.Refusal(Found, Able with { CanManipulate = false }));

            string unreachable = FireRules.Refusal(new FireFound(30, 40, Start with { Reachable = false }), Able)!;
            Assert.Contains("reach", unreachable);
            Assert.Contains("(31,42)", unreachable);

            string outside = FireRules.Refusal(new FireFound(30, 40, Start with { OutsideYourAllowedArea = "Kitchen" }), Able)!;
            Assert.Contains("(31,42)", outside);
            Assert.Contains("Kitchen", outside);
        }

        [Fact]
        public void NoFireNearTheCellNamesTheCellTheSearchRadiusAndTheNearestFire()
        {
            string refusal = FireRules.Refusal(new NoFireNear(10, 20, new FireCell(55, 66)), Able)!;

            Assert.Contains("(10,20)", refusal);
            Assert.Contains(FireRules.SearchCells + " cells", refusal);
            Assert.Contains("(55,66)", refusal);
        }

        [Fact]
        public void NoFireOnTheMapSaysSo()
        {
            string refusal = FireRules.Refusal(new NoFireNear(10, 20, null), Able)!;

            Assert.Contains("(10,20)", refusal);
            Assert.Contains("no fire burns on your map", refusal);
        }

        [Fact]
        public void FightingGoesAheadExactlyWhenNoCauseHolds()
        {
            foreach (int bits in Enumerable.Range(0, 32))
            {
                bool disabled = (bits & 1) != 0;
                bool hurtHands = (bits & 2) != 0;
                bool noFire = (bits & 4) != 0;
                bool unreachable = (bits & 8) != 0;
                bool outsideArea = (bits & 16) != 0;
                FireSearch search = noFire
                    ? new NoFireNear(30, 40, null)
                    : new FireFound(30, 40, Start with { Reachable = !unreachable, OutsideYourAllowedArea = outsideArea ? "Home" : null });
                var you = new FirefighterFacts { FirefightingDisabled = disabled, CanManipulate = !hurtHands };
                bool anyCause = disabled || hurtHands || noFire || unreachable || outsideArea;

                Assert.Equal(anyCause, FireRules.Refusal(search, you) != null);
            }
        }

        [Fact]
        public void FightingNamesTheFireAndCountsTheOthersNearIt()
        {
            string many = FireRules.Fighting(Start);
            string one = FireRules.Fighting(Start with { FiresAround = 1 });

            Assert.Contains("(31,42)", many);
            Assert.Contains("6 other fires", many);
            Assert.Contains("(31,42)", one);
            Assert.DoesNotContain("other", one);
        }
    }
}
