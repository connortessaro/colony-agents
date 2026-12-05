using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed class ChoiceWatch
    {
        private readonly HashSet<int> seen = new HashSet<int>();

        public OwedTurn OwedTurn { get; } = new OwedTurn();

        public bool See(IReadOnlyCollection<int> openChoices)
        {
            bool anyNew = false;
            foreach (int choice in openChoices)
                anyNew |= seen.Add(choice);
            if (anyNew)
                OwedTurn.Owe();
            if (openChoices.Count == 0)
                OwedTurn.Forget();
            return anyNew;
        }
    }
}
