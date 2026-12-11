namespace ColonyAgents.Core
{
    public sealed record ModelCallResult(int Status, string Body, int LatencyMs, string TransportError);

    public static class RequestRules
    {
        public static ModelReply ReadReply(ModelCallResult result)
        {
            if (result.TransportError.Length > 0)
                return new ReplyFailed("the call failed: " + result.TransportError);
            ModelReply reply = ModelReplyParser.Parse(result.Body);
            if (reply is ReplyFailed failed && result.Status != 200)
                return new ReplyFailed("HTTP " + result.Status + ": " + failed.Reason);
            return reply;
        }

        public static bool KeyRefused(int status)
        {
            return status == 401 || status == 403;
        }
    }
}
