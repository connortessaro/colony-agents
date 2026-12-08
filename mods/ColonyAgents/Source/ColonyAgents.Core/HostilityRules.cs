namespace ColonyAgents.Core
{
    public enum HostilityAnswer { Attack, Flee }

    public static class HostilityRules
    {
        public static HostilityAnswer AnswerFor(bool canDoViolence)
        {
            return canDoViolence ? HostilityAnswer.Attack : HostilityAnswer.Flee;
        }
    }
}
