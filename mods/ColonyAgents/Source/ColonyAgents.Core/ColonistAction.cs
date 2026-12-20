namespace ColonyAgents.Core
{
    public abstract record ColonistAction
    {
        public abstract string Line { get; }

        public virtual bool StartsJob => false;

        public virtual bool Drafts => false;
    }

    public abstract record ActionResult;

    public sealed record Done(string Description) : ActionResult;

    public sealed record Refused(string Reason) : ActionResult;
}
