using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class TradeToolTests
    {
        [Fact]
        public void AToolCallBuysACountOfAnItem()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("trade", @"{""deal"":""buy"",""count"":5,""item"":""herbal medicine""}"), ToolSets.Overseer, out ColonistAction? action, out _));

            Assert.Equal(new TradeGoods(TradeDirection.Buy, 5, "herbal medicine"), action);
        }

        [Fact]
        public void AToolCallCanNameTheNegotiator()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("trade", @"{""deal"":""sell"",""count"":200,""item"":""wood"",""negotiator"":""Bob""}"), ToolSets.Overseer, out ColonistAction? action, out _));

            Assert.Equal(new TradeGoods(TradeDirection.Sell, 200, "wood", "Bob"), action);
        }

        [Fact]
        public void ADealThatIsNeitherBuyNorSellIsRefused()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("trade", @"{""deal"":""gift"",""count"":5,""item"":""wood""}"), ToolSets.Overseer, out _, out string error));

            Assert.Contains("buy", error);
            Assert.Contains("sell", error);
        }

        [Fact]
        public void ACountBelowOneIsRefused()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("trade", @"{""deal"":""buy"",""count"":0,""item"":""wood""}"), ToolSets.Overseer, out _, out string error));

            Assert.Contains("count", error);
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameOrder()
        {
            Assert.True(ActionText.TryParse("trade buy 5 herbal medicine", out ColonistAction? buy, out _));
            Assert.Equal(new TradeGoods(TradeDirection.Buy, 5, "herbal medicine"), buy);
            Assert.True(ActionText.TryParse(buy.Line, out ColonistAction? again, out _));
            Assert.Equal(buy, again);

            Assert.True(ActionText.TryParse("trade sell 200 wood by Bob", out ColonistAction? sell, out _));
            Assert.Equal(new TradeGoods(TradeDirection.Sell, 200, "wood", "Bob"), sell);
            Assert.True(ActionText.TryParse(sell.Line, out ColonistAction? sellAgain, out _));
            Assert.Equal(sell, sellAgain);
        }

        [Fact]
        public void AHotkeyLineWithoutAnItemIsRefused()
        {
            Assert.False(ActionText.TryParse("trade buy 5", out _, out string error));

            Assert.Contains("trade", error);
        }
    }
}
