namespace ColonyAgents.Core
{
    public static class PlanNote
    {
        public const int MostCharacters = 600;

        public static string Cut(string written)
        {
            string text = Written(written);
            if (text.Length <= MostCharacters)
                return text;
            int keep = char.IsHighSurrogate(text[MostCharacters - 1]) ? MostCharacters - 1 : MostCharacters;
            return text.Substring(0, keep);
        }

        private static string Written(string written)
        {
            return SafeText.WithoutInvalidXml(written).Trim();
        }

        public static string Saved(string written)
        {
            int writtenLength = Written(written).Length;
            int keptLength = Cut(written).Length;
            if (keptLength == writtenLength)
                return "saved your plan note";
            return "saved only the first " + keptLength + " of " + writtenLength + " characters of your plan note";
        }
    }
}
