namespace ColonyAgents.Core
{
    public enum StatusKind
    {
        Off,
        Stopped,
        Thinking,
        Waiting,
        Retrying,
    }

    public sealed record StatusView(StatusKind Kind, int Number, string Reason);
}
