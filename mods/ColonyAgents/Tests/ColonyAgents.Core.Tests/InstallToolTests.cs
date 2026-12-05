using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class InstallToolTests
    {
        [Fact]
        public void AToolCallInstallsAnItemAtACell()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("install", @"{""item"":""small sculpture"",""x"":40,""z"":22}"), ToolSets.Overseer, out ColonistAction? action, out _));

            Assert.Equal(new InstallItem(40, 22, "small sculpture"), action);
        }

        [Fact]
        public void AToolCallWithoutAnItemIsRefused()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("install", @"{""x"":40,""z"":22}"), ToolSets.Overseer, out _, out string error));

            Assert.Contains("item", error);
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameOrder()
        {
            Assert.True(ActionText.TryParse("install 40 22 small sculpture", out ColonistAction? action, out _));
            Assert.Equal(new InstallItem(40, 22, "small sculpture"), action);
            Assert.True(ActionText.TryParse(action.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
        }

        [Fact]
        public void AnItemThatIsNotWaitingIsRefusedWithTheItemsThatAre()
        {
            string refusal = InstallRules.NoSuchItem("grand sculpture", new[] { "small sculpture", "chess table" });

            Assert.Contains("grand sculpture", refusal);
            Assert.Contains("small sculpture", refusal);
            Assert.Contains("chess table", refusal);
        }

        [Fact]
        public void WithNothingWaitingTheRefusalSaysHowArtIsMade()
        {
            string refusal = InstallRules.NoSuchItem("small sculpture", Array.Empty<string>());

            Assert.Contains("bill", refusal);
        }

        [Fact]
        public void ACellTheItemCannotGoOnIsRefusedWithTheGamesReason()
        {
            string refusal = InstallRules.CannotPlace("small sculpture", 40, 22, "Space already occupied");

            Assert.Contains("(40,22)", refusal);
            Assert.Contains("Space already occupied", refusal);
        }

        [Fact]
        public void APlacedItemNamesTheCellAndWhoCarriesIt()
        {
            Done done = InstallRules.Placed("small sculpture", 40, 22);

            Assert.Contains("small sculpture", done.Description);
            Assert.Contains("(40,22)", done.Description);
            Assert.Contains("Construction", done.Description);
        }
    }
}
