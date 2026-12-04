using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class AllowRulesTests
    {
        [Fact]
        public void NoItemOfThatLabelOnTheMapIsRefused()
        {
            Assert.Equal("no item named Steel on the map", AllowRules.NoItemOnTheMap("Steel"));
        }

        [Fact]
        public void AnItemThatIsNotForbiddenIsRefused()
        {
            Assert.Equal("the Steel on the map is not forbidden", AllowRules.NoneForbidden("Steel"));
        }

        [Fact]
        public void AllowedNamesTheItemItsStackCountAndWhoMayTakeIt()
        {
            Assert.Equal("allowed Steel x30, so anyone may take it", AllowRules.Allowed("Steel", 30));
            Assert.Equal("allowed Revolver, so anyone may take it", AllowRules.Allowed("Revolver", 1));
        }
    }
}
