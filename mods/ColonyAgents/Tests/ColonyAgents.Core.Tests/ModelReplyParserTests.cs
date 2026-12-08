using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ModelReplyParserTests
    {
        private const string ToolReply = @"{""id"":""1"",""choices"":[{""index"":0,""finish_reason"":""tool_calls"",""message"":{""role"":""assistant"",""content"":null,""reasoning_content"":""I am hungry."",""tool_calls"":[{""id"":""c1"",""type"":""function"",""function"":{""name"":""eat"",""arguments"":""{}""}}]}}],""usage"":{""prompt_tokens"":900,""completion_tokens"":40,""total_tokens"":940}}";

        [Fact]
        public void ToolCallBecomesChoseToolWithThinkingAndUsage()
        {
            ModelReply reply = ModelReplyParser.Parse(ToolReply);

            ChoseTool chose = Assert.IsType<ChoseTool>(reply);
            Assert.Equal(new[] { new ToolCall("eat", "{}") }, chose.Calls);
            Assert.Equal("I am hungry.", chose.Thinking);
            Assert.Equal(new TokenUsage(900, 40), chose.Usage);
        }

        [Theory]
        [InlineData(@"{""choices"":[1]}")]
        [InlineData(@"{""choices"":[{""message"":{""tool_calls"":[""eat""]}}]}")]
        [InlineData(@"{""choices"":[{""message"":{""content"":""hi"",""reasoning_content"":""\ud800""}}]}")]
        [InlineData(@"{""choices"":[{""message"":{""content"":""\ud800""}}]}")]
        public void AReplyWithAnUnexpectedShapeIsAFailureNotAnException(string body)
        {
            Assert.IsType<ReplyFailed>(ModelReplyParser.Parse(body));
        }

        [Fact]
        public void ANullErrorFieldNextToValidChoicesIsNotAnError()
        {
            string body = ToolReply.Replace(@"{""id"":""1"",", @"{""id"":""1"",""error"":null,");

            Assert.IsType<ChoseTool>(ModelReplyParser.Parse(body));
        }

        [Fact]
        public void AnEmptyErrorFieldNextToValidChoicesIsNotAnError()
        {
            string body = ToolReply.Replace(@"{""id"":""1"",", @"{""id"":""1"",""error"":"""",");

            Assert.IsType<ChoseTool>(ModelReplyParser.Parse(body));
        }

        [Fact]
        public void ArgumentsGivenAsAnObjectAreKeptAsText()
        {
            string body = @"{""choices"":[{""message"":{""tool_calls"":[{""function"":{""name"":""goto"",""arguments"":{""x"":62,""z"":94}}}]}}]}";

            ChoseTool chose = Assert.IsType<ChoseTool>(ModelReplyParser.Parse(body));

            Assert.Equal("goto", chose.Calls[0].Name);
            Assert.Equal(@"{""x"":62,""z"":94}", chose.Calls[0].ArgumentsJson);
        }

        [Fact]
        public void SeveralToolCallsAreAllKeptWithTheFirstAtIndexZero()
        {
            string body = @"{""choices"":[{""message"":{""tool_calls"":[{""function"":{""name"":""rest"",""arguments"":""{}""}},{""function"":{""name"":""eat"",""arguments"":""{}""}}]}}]}";

            ChoseTool chose = Assert.IsType<ChoseTool>(ModelReplyParser.Parse(body));

            Assert.Equal(new[] { "rest", "eat" }, chose.Calls.Select(call => call.Name));
        }

        [Fact]
        public void TextWithoutAToolCallBecomesSaidOnly()
        {
            string body = @"{""choices"":[{""finish_reason"":""stop"",""message"":{""content"":""I will rest.""}}]}";

            SaidOnly said = Assert.IsType<SaidOnly>(ModelReplyParser.Parse(body));

            Assert.Equal("I will rest.", said.Text);
            Assert.Equal(new TokenUsage(0, 0), said.Usage);
        }

        [Fact]
        public void ErrorObjectBecomesFailedWithTheServicesMessage()
        {
            ReplyFailed failed = Assert.IsType<ReplyFailed>(ModelReplyParser.Parse(@"{""error"":{""code"":""1002"",""message"":""Authorization Token Invalid""}}"));

            Assert.Equal("the service said: Authorization Token Invalid", failed.Reason);
        }

        [Fact]
        public void TopLevelMessageWithoutChoicesBecomesFailed()
        {
            ReplyFailed failed = Assert.IsType<ReplyFailed>(ModelReplyParser.Parse(@"{""code"":401,""message"":""token expired""}"));

            Assert.Equal("the service said: token expired", failed.Reason);
        }

        [Fact]
        public void NotJsonBecomesFailedWithTheStartOfTheBody()
        {
            ReplyFailed failed = Assert.IsType<ReplyFailed>(ModelReplyParser.Parse("<html>Bad gateway</html>"));

            Assert.Equal("the reply is not JSON: <html>Bad gateway</html>", failed.Reason);
        }

        [Fact]
        public void EmptyChoicesBecomesFailed()
        {
            Assert.Equal("the reply has no choices", Assert.IsType<ReplyFailed>(ModelReplyParser.Parse(@"{""choices"":[]}")).Reason);
        }

        [Fact]
        public void MessageWithNeitherToolNorTextNamesTheFinishReason()
        {
            string body = @"{""choices"":[{""finish_reason"":""length"",""message"":{""content"":""""}}]}";

            Assert.Equal("the reply has neither a tool call nor text (finish_reason: length)", Assert.IsType<ReplyFailed>(ModelReplyParser.Parse(body)).Reason);
        }
    }
}
