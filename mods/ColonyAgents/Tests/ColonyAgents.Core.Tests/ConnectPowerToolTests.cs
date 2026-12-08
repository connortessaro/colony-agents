using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ConnectPowerToolTests
    {
        private static readonly PowerTarget Heater = new PowerTarget("electric heater", 30, 12);

        private static ConnectFacts Facts(params (int X, int Z)[] conduits)
        {
            return new ConnectFacts(Heater, "power conduit", conduits, NobodyCanConstruct: false, NobodyHasConstructionOn: false,
                new[] { new MaterialCount("steel", conduits.Length, 75) });
        }

        [Fact]
        public void AToolCallConnectsTheBuildingAtACell()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("connect_power", @"{""x"":30,""z"":12}"), ToolSets.Overseer, out ColonistAction? action, out _));
            Assert.Equal(new ConnectPower(30, 12), action);
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameOrder()
        {
            Assert.True(ActionText.TryParse("connect_power 30 12", out ColonistAction? action, out _));
            Assert.Equal(new ConnectPower(30, 12), action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
        }

        [Fact]
        public void PlacingNamesHowManyConduitsAndTheCellsAtBothEnds()
        {
            string placed = PowerRules.Placed(Facts((21, 5), (22, 5), (23, 5), (23, 6)));

            Assert.Contains("4", placed);
            Assert.Contains("(21,5)", placed);
            Assert.Contains("(23,6)", placed);
            Assert.Contains("(30,12)", placed);
        }

        [Fact]
        public void APowerLineAlreadyInReachPlacesNoConduit()
        {
            string placed = PowerRules.Placed(Facts());

            Assert.Contains("0", placed);
            Assert.Contains("(30,12)", placed);
        }

        [Fact]
        public void TooLittleMaterialIsRefusedWithWhatIsNeededAndWhatTheMapHas()
        {
            var facts = Facts((21, 5), (22, 5)) with { Materials = new[] { new MaterialCount("steel", 40, 7) } };

            string? refusal = PowerRules.Refusal(facts);

            Assert.NotNull(refusal);
            Assert.Contains("40 steel", refusal);
            Assert.Contains("7 steel", refusal);
        }

        [Fact]
        public void EnoughMaterialAndABuilderIsNoRefusal()
        {
            Assert.Null(PowerRules.Refusal(Facts((21, 5), (22, 5))));
        }

        [Fact]
        public void NobodyToBuildIsRefused()
        {
            string? refusal = PowerRules.Refusal(Facts((21, 5)) with { NobodyCanConstruct = true });

            Assert.NotNull(refusal);
            Assert.Contains("Construction", refusal);
        }

        [Fact]
        public void ARefusalNamesTheCause()
        {
            Assert.Contains("generator", PowerRules.NothingToConnectFrom(Heater));
            Assert.Contains("path", PowerRules.NoPath(Heater));
            Assert.Contains("(30,12)", PowerRules.NoPath(Heater));
            Assert.Contains(ConduitRoutes.MostConduits.ToString(), PowerRules.TooLong(Heater));
        }

        [Fact]
        public void TheOverseerIsToldHowPowerWorks()
        {
            Assert.Contains("connect_power", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("generator", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("batter", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("heater", OverseerText.SystemFor(ToolSets.Overseer), StringComparison.OrdinalIgnoreCase);
        }
    }
}
