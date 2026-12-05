namespace ColonyAgents.Core
{
    public sealed class OwedTurn
    {
        private bool owedWhenTaken;

        public bool IsOwed { get; private set; }

        public void Owe()
        {
            IsOwed = true;
        }

        public void Forget()
        {
            IsOwed = false;
        }

        public void Taken()
        {
            owedWhenTaken = IsOwed;
            IsOwed = false;
        }

        public void Failed()
        {
            if (owedWhenTaken)
                IsOwed = true;
            owedWhenTaken = false;
        }
    }
}
