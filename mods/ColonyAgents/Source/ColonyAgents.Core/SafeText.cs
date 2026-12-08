using System.Text;

namespace ColonyAgents.Core
{
    public static class SafeText
    {
        public static string WithoutInvalidXml(string text)
        {
            var kept = new StringBuilder(text.Length);
            for (int index = 0; index < text.Length; index++)
            {
                char character = text[index];
                if (char.IsHighSurrogate(character) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
                {
                    kept.Append(character).Append(text[index + 1]);
                    index++;
                }
                else if (char.IsSurrogate(character))
                {
                    continue;
                }
                else if (character == '\t' || character == '\n' || character == '\r' || (character >= 0x20 && character < 0xFFFE))
                {
                    kept.Append(character);
                }
            }
            return kept.ToString();
        }

        public static string CleanAndCut(string written, int mostCharacters)
        {
            string text = WithoutInvalidXml(written).Trim();
            if (text.Length <= mostCharacters)
                return text;
            int keep = char.IsHighSurrogate(text[mostCharacters - 1]) ? mostCharacters - 1 : mostCharacters;
            return text.Substring(0, keep);
        }

        public static string Cap(string text, int mostCharacters)
        {
            if (text.Length <= mostCharacters)
                return text;
            int keep = mostCharacters - 3;
            if (keep > 0 && char.IsHighSurrogate(text[keep - 1]))
                keep--;
            return text.Substring(0, keep) + "...";
        }
    }
}
