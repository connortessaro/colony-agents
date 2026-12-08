using System.Globalization;

namespace ColonyAgents.Core
{
    public static class NumberWords
    {
        public static bool IsWholeNumber(string word)
        {
            return int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
        }
    }
}
