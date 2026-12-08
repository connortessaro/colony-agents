using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class RequestRulesTests
    {
        private static readonly ModelReply Failed = new ReplyFailed("HTTP 500: server error");
        private static readonly ModelReply Answer = new SaidOnly("all is well", "", new TokenUsage(10, 5));

        [Theory]
        [InlineData(401)]
        [InlineData(403)]
        public void ARefusedKeyStopsTheOverseer(int status)
        {
            Assert.Equal(RequestOutcome.KeyRefused, RequestRules.Outcome(status, new ReplyFailed("HTTP " + status + ": no")));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(429)]
        [InlineData(500)]
        [InlineData(503)]
        public void ATransportErrorOrABusyServerIsTriedAgain(int status)
        {
            Assert.Equal(RequestOutcome.TryAgain, RequestRules.Outcome(status, Failed));
        }

        [Fact]
        public void AReplyWithTextOrToolCallsIsAnAnswer()
        {
            Assert.Equal(RequestOutcome.Answered, RequestRules.Outcome(200, Answer));
            Assert.Equal(RequestOutcome.Answered, RequestRules.Outcome(200, new ChoseTool(new[] { new ToolCall("wait", "{}") }, "", new TokenUsage(10, 5))));
        }

        [Theory]
        [InlineData(1, 30)]
        [InlineData(2, 60)]
        [InlineData(3, 120)]
        [InlineData(4, 240)]
        [InlineData(5, 300)]
        [InlineData(40, 300)]
        public void TheWaitDoublesAfterEachFailureUpToFiveMinutes(int failuresInARow, int waitSeconds)
        {
            Assert.Equal(waitSeconds, RequestRules.RetryWaitSeconds(failuresInARow));
        }

        private const string WaitReply = @"{""choices"":[{""message"":{""tool_calls"":[{""function"":{""name"":""wait"",""arguments"":""{}""}}]}}]}";

        [Fact]
        public void ACallThatNeverReachedTheServiceNamesTheTransportError()
        {
            ModelReply reply = RequestRules.ReadReply(new ModelCallResult(0, "", 60000, "TaskCanceledException: timed out"));

            ReplyFailed failed = Assert.IsType<ReplyFailed>(reply);
            Assert.Contains("TaskCanceledException: timed out", failed.Reason);
        }

        [Fact]
        public void AnUnreadableReplyWithAnErrorStatusNamesTheStatus()
        {
            ModelReply reply = RequestRules.ReadReply(new ModelCallResult(503, "busy", 120, ""));

            ReplyFailed failed = Assert.IsType<ReplyFailed>(reply);
            Assert.Contains("503", failed.Reason);
            Assert.Contains("busy", failed.Reason);
        }

        [Fact]
        public void AnUnreadableReplyWithStatus200DoesNotNameAStatus()
        {
            ModelReply reply = RequestRules.ReadReply(new ModelCallResult(200, "busy", 120, ""));

            ReplyFailed failed = Assert.IsType<ReplyFailed>(reply);
            Assert.DoesNotContain("200", failed.Reason);
            Assert.Contains("busy", failed.Reason);
        }

        [Theory]
        [InlineData(200)]
        [InlineData(500)]
        public void AReadableReplyIsKeptWhateverTheStatus(int status)
        {
            ModelReply reply = RequestRules.ReadReply(new ModelCallResult(status, WaitReply, 120, ""));

            ChoseTool chose = Assert.IsType<ChoseTool>(reply);
            Assert.Equal("wait", Assert.Single(chose.Calls).Name);
        }
    }
}
