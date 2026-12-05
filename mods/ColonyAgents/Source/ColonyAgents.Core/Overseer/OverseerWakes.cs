using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed class OverseerWakes
    {
        private readonly IReadOnlyList<(OwedTurn Turn, string Reason)> all;

        public OverseerWakes()
        {
            all = new[]
            {
                (PlayPressed, "the player pressed Play"),
                (Trouble.OwedTurn, "trouble began"),
                (Choices.OwedTurn, "an event waits for an answer"),
                (Messages.OwedTurn, "a colonist sent something urgent"),
            };
        }

        public OwedTurn PlayPressed { get; } = new OwedTurn();

        public TroubleWatch Trouble { get; } = new TroubleWatch();

        public ChoiceWatch Choices { get; } = new ChoiceWatch();

        public MessagesToOverseer Messages { get; } = new MessagesToOverseer();

        public bool AnyOwed => all.Any(wake => wake.Turn.IsOwed);

        public string Reason
        {
            get
            {
                foreach ((OwedTurn turn, string reason) in all)
                    if (turn.IsOwed)
                        return reason;
                return "timed turn";
            }
        }

        public void Taken()
        {
            foreach ((OwedTurn turn, _) in all)
                turn.Taken();
        }

        public void Failed()
        {
            foreach ((OwedTurn turn, _) in all)
                turn.Failed();
        }
    }
}
