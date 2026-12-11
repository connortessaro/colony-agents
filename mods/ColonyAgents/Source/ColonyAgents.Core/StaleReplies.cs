namespace ColonyAgents.Core
{
    public sealed record ColonistNow(bool Dead, bool InColony, bool Downed, bool InMentalBreak, bool Drafted, int? PlayerOrderedJobId);

    public static class StaleReplies
    {
        public static string? WhyDropped(ColonistNow atCall, ColonistNow atReply)
        {
            if (atReply.Dead)
                return "the colonist died while the model was answering";
            if (!atReply.InColony)
                return "the colonist left the colony while the model was answering";
            if (atReply.Downed)
                return "the colonist went down while the model was answering";
            if (atReply.InMentalBreak)
                return "the colonist had a mental break while the model was answering";
            if (atReply.Drafted != atCall.Drafted)
                return (atReply.Drafted ? "the player drafted" : "the player undrafted") + " the colonist while the model was answering";
            if (atReply.PlayerOrderedJobId != null && atReply.PlayerOrderedJobId != atCall.PlayerOrderedJobId)
                return "the player gave the colonist an order while the model was answering";
            return null;
        }
    }
}
