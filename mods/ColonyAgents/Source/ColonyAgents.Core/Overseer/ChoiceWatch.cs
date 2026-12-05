using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed class ChoiceWatch
    {
        private readonly HashSet<int> seen = new HashSet<int>();

        private readonly OwedTurn owedTurn = new OwedTurn();

        public bool TurnOwed => owedTurn.IsOwed;

        public bool See(IReadOnlyCollection<int> openChoices)
        {
            bool anyNew = false;
            foreach (int choice in openChoices)
                anyNew |= seen.Add(choice);
            if (anyNew)
                owedTurn.Owe();
            if (openChoices.Count == 0)
                owedTurn.Forget();
            return anyNew;
        }

        public void TurnTaken()
        {
            owedTurn.Taken();
        }

        public void TurnFailed()
        {
            owedTurn.Failed();
        }
    }
}
