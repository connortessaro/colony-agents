using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed class ChoiceWatch
    {
        private readonly HashSet<int> seen = new HashSet<int>();

        public bool TurnOwed { get; private set; }

        public bool See(IReadOnlyCollection<int> openChoices)
        {
            bool anyNew = false;
            foreach (int choice in openChoices)
                anyNew |= seen.Add(choice);
            if (anyNew)
                TurnOwed = true;
            if (openChoices.Count == 0)
                TurnOwed = false;
            return anyNew;
        }

        public void TurnTaken()
        {
            TurnOwed = false;
        }
    }
}
