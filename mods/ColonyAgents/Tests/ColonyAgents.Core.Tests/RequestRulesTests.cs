using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class RequestRulesTests
    {
        [Theory]
        [InlineData(401, true)]
        [InlineData(403, true)]
        [InlineData(0, false)]
        [InlineData(429, false)]
        [InlineData(500, false)]
        public void OnlyUnauthorizedAndForbiddenMeanTheKeyWasRefused(int status, bool refused)
        {
            Assert.Equal(refused, RequestRules.KeyRefused(status));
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
