namespace ColonyAgents.Core
{
    public enum StatusKind
    {
        Off,
        Stopped,
        Thinking,
        Due,
        Waiting,
        Retrying,
    }

    public sealed record StatusView(StatusKind Kind, int Number, string Reason);
}
