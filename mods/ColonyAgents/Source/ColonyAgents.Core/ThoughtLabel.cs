namespace ColonyAgents.Core
{
    public static class ThoughtLabel
    {
        public static string From(string? labelFromGame, string? definitionLabel, string definitionName)
        {
            if (!string.IsNullOrWhiteSpace(labelFromGame))
                return labelFromGame;
            if (!string.IsNullOrWhiteSpace(definitionLabel))
                return definitionLabel;
            return definitionName;
        }
    }
}
