namespace ColonyAgents.Core
{
    public static class IdentityText
    {
        public const int MostCharacters = 400;

        public static string Cut(string written)
        {
            return SafeText.CleanAndCut(written, MostCharacters);
        }
    }
}
