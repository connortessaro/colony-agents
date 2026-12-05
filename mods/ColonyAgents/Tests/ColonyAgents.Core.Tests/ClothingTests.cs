using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ClothingTests
    {
        private static readonly string[] Policies = { "Anything", "Worker", "Soldier", "Nudist" };

        private static ColonistAction FromCall(string tool, string json)
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall(tool, json), ToolSets.Overseer, out ColonistAction? action, out string error), error);
            return action!;
        }

        private static ColonistAction FromLine(string line)
        {
            Assert.True(ActionText.TryParse(line, out ColonistAction? action, out string error), error);
            Assert.True(ActionText.TryParse(action!.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
            return action;
        }

        [Fact]
        public void DressNamesAColonistOrAllAndAPolicy()
        {
            Assert.Equal(new DressColonist("all", "Soldier"), FromCall("dress", @"{""colonist"":""all"",""policy"":""Soldier"",""thought"":""t""}"));
            Assert.Equal(new DressColonist("Ana", "Winter wear"), FromLine("dress Ana Winter wear"));
        }

        [Fact]
        public void ApparelPolicyNamesARuleWhatAndAPolicy()
        {
            Assert.Equal(new ChangeApparelPolicy("Winter", StorageRule.Allow, "parka"),
                FromCall("apparel_policy", @"{""policy"":""Winter"",""rule"":""allow"",""what"":""parka"",""thought"":""t""}"));
            Assert.Equal(new ChangeApparelPolicy("Winter wear", StorageRule.Disallow, "flak vest"), FromLine("apparel_policy disallow flak vest in Winter wear"));
            Assert.False(ActionText.TryParse("apparel_policy allow parka", out _, out _));
        }

        [Fact]
        public void DressingNeedsAPolicyThatExistsAndNamesThePolicies()
        {
            Assert.Equal("Soldier", Assert.IsType<PolicyFound>(ApparelRules.PickToDress("soldier", Policies)).Label);

            string reason = Assert.IsType<PolicyRefused>(ApparelRules.PickToDress("Winter", Policies)).Reason;
            Assert.Contains("Winter", reason);
            Assert.All(Policies, policy => Assert.Contains(policy, reason));
            Assert.Contains("apparel_policy", reason);
        }

        [Fact]
        public void ChangingAnUnknownPolicyMakesIt()
        {
            Assert.Equal("Worker", Assert.IsType<PolicyFound>(ApparelRules.PickToChange("worker", Policies)).Label);
            Assert.Equal("Winter", Assert.IsType<PolicyToMake>(ApparelRules.PickToChange("Winter", Policies)).Label);
        }

        [Fact]
        public void APolicyLeftWithFewItemsListsWhatItAllowsAndOneLeftWithManyListsWhatItRefuses()
        {
            string few = ApparelRules.PolicyNow("Winter", made: true, changed: new string[0], allowed: new[] { "parka", "tuque" }, refused: new[] { "duster", "flak vest", "cowboy hat" });
            Assert.Contains("Winter", few);
            Assert.Contains("parka", few);
            Assert.Contains("tuque", few);
            Assert.DoesNotContain("duster", few);

            string many = ApparelRules.PolicyNow("Worker", made: false, changed: new string[0], allowed: new[] { "parka", "tuque", "duster" }, refused: new[] { "flak vest" });
            Assert.Contains("flak vest", many);
            Assert.DoesNotContain("tuque", many);
        }

        [Fact]
        public void APolicyNamesTheItemsTheOrderChangedEvenWhenItAllowsManyOthers()
        {
            var keptGear = Enumerable.Range(1, ApparelRules.MostItemsNamed + 5).Select(number => "utility pack " + number).ToList();
            var allowed = keptGear.Append("parka").ToList();
            var refused = Enumerable.Range(1, allowed.Count + 10).Select(number => "shirt " + number).ToList();

            string result = ApparelRules.PolicyNow("Winter", made: true, changed: new[] { "parka" }, allowed: allowed, refused: refused);

            Assert.Contains("parka", result);
        }

        [Fact]
        public void DressedNamesTheColonistsAndThePolicy()
        {
            string done = ApparelRules.Dressed(new[] { "Ana", "Bo" }, "Winter");

            Assert.Contains("Ana", done);
            Assert.Contains("Bo", done);
            Assert.Contains("Winter", done);
        }

        [Fact]
        public void TheSectionListsThePoliciesAndEachColonistsPolicyClothesAndComfort()
        {
            var facts = new ClothingFacts(
                Policies,
                new[]
                {
                    new ColonistClothes("Ana", "Soldier", new[] { "cloth parka", "flak vest" }, -38.4, 31.2),
                    new ColonistClothes("Bo", null, new string[0], 16, 26),
                });

            string section = ClothingText.Section(facts);

            Assert.All(Policies, policy => Assert.Contains(policy, section.Split('\n')[0]));
            string ana = section.Split('\n').Single(line => line.Contains("Ana"));
            Assert.Contains("Soldier", ana);
            Assert.Contains("cloth parka", ana);
            Assert.Contains("flak vest", ana);
            Assert.Contains("-38", ana);
            Assert.Contains("31", ana);
            string bo = section.Split('\n').Single(line => line.Contains("Bo"));
            Assert.Contains("16", bo);
            Assert.Contains("26", bo);
            Assert.DoesNotContain("Soldier", bo);
        }

        [Fact]
        public void TheOverseerKnowsToDressColonistsForTheSeason()
        {
            Assert.Contains("dress", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("apparel_policy", OverseerText.SystemFor(ToolSets.Overseer));
        }

        [Fact]
        public void TheOverseerMessageCarriesWhatEachColonistWears()
        {
            var facts = new OverseerFacts(new OverseenColonist[0], new ColonyFacts(), 0, 0)
            {
                Clothing = new ClothingFacts(Policies, new[] { new ColonistClothes("Ana", "Soldier", new[] { "cloth parka" }, -20, 31) }),
            };

            string message = OverseerText.UserMessage(facts, new OverseerMemory(new DecisionNote[0]));

            Assert.Contains("cloth parka", message.Split('\n').Single(line => line.Contains("Ana")));
        }
    }
}
