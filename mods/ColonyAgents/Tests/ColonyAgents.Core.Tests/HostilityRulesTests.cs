using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class HostilityRulesTests
    {
        [Fact]
        public void AColonistWhoCanFightAnswersHostilesByAttacking()
        {
            Assert.Equal(HostilityAnswer.Attack, HostilityRules.AnswerFor(canDoViolence: true));
        }

        [Fact]
        public void AColonistWhoCannotFightKeepsFleeing()
        {
            Assert.Equal(HostilityAnswer.Flee, HostilityRules.AnswerFor(canDoViolence: false));
        }
    }
}
