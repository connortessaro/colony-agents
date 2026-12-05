using System;

namespace ColonyAgents.Core
{
    public enum RequestOutcome
    {
        Answered,
        TryAgain,
        KeyRefused,
    }

    public static class RequestRules
    {
        public const int FirstRetrySeconds = 30;
        public const int LongestRetrySeconds = 300;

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
