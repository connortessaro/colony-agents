using System;

namespace ColonyAgents.Core
{
    public enum RequestOutcome
    {
        Answered,
        TryAgain,
        KeyRefused,
    }

    public sealed record ModelCallResult(int Status, string Body, int LatencyMs, string TransportError);

    public static class RequestRules
    {
        public const int FirstRetrySeconds = 30;
        public const int LongestRetrySeconds = 300;

        public static ModelReply ReadReply(ModelCallResult result)
        {
            if (result.TransportError.Length > 0)
                return new ReplyFailed("the call failed: " + result.TransportError);
            ModelReply reply = ModelReplyParser.Parse(result.Body);
            if (reply is ReplyFailed failed && result.Status != 200)
                return new ReplyFailed("HTTP " + result.Status + ": " + failed.Reason);
            return reply;
        }

        public static RequestOutcome Outcome(int status, ModelReply reply)
        {
            if (reply is not ReplyFailed)
                return RequestOutcome.Answered;
            return KeyRefused(status) ? RequestOutcome.KeyRefused : RequestOutcome.TryAgain;
        }

        public static bool KeyRefused(int status)
        {
            return status == 401 || status == 403;
        }

        public static int RetryWaitSeconds(int failuresInARow)
        {
            int doublings = Math.Clamp(failuresInARow - 1, 0, 10);
            return Math.Min(LongestRetrySeconds, FirstRetrySeconds << doublings);
        }
    }
}
