namespace ColonyAgents.Core
{
    public static class PlanNote
    {
        public const int MostCharacters = 600;

        public static string Cut(string written)
        {
            return SafeText.CleanAndCut(written, MostCharacters);
        }
    }
}
