namespace ColonyAgents.Core
{
    public enum OverseerMode
    {
        Off,
        Play,
    }

    public sealed record OverseerControl(OverseerMode Mode, int Handovers)
    {
        public const string ControlChangedHands = "control changed hands while the model was thinking";

        public OverseerControl Hand(OverseerMode to)
        {
            return to == Mode ? this : new OverseerControl(to, Handovers + 1);
        }

        public string? WhyDrop(int handoversWhenAsked)
        {
            return handoversWhenAsked == Handovers ? null : ControlChangedHands;
        }

        public static DecisionNote DroppedReplyNote(string reason)
        {
            return new DecisionNote("(a reply that arrived late)", "Refused: " + reason + ", so none of its orders were given");
        }
    }
}
