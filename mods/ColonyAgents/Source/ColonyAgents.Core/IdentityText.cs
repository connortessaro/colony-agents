using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record StoryLine(string Title, string Description);

    public static class IdentityText
    {
        public const int MostCharacters = 400;

        public static string Cut(string written)
        {
            return SafeText.CleanAndCut(written, MostCharacters);
        }

        public static string Seed(IReadOnlyList<StoryLine> backstories, IReadOnlyList<StoryLine> traits)
        {
            var parts = new List<string>();
            if (backstories.Count > 0)
                parts.Add("My backstory: " + string.Join(", then ", backstories.Select(story => story.Title)) + ".");
            if (traits.Count > 0)
                parts.Add("My traits: " + string.Join(", ", traits.Select(trait => trait.Title)) + ".");
            foreach (StoryLine line in backstories.Concat(traits))
            {
                string sentence = FirstSentence(line.Description);
                if (sentence.Length > 0)
                    parts.Add(sentence);
            }
            return Cut(string.Join(" ", parts));
        }

        private static string FirstSentence(string description)
        {
            string text = description.Trim();
            for (int index = 0; index < text.Length; index++)
            {
                bool endsSentence = text[index] == '.' || text[index] == '!' || text[index] == '?';
                if (endsSentence && (index + 1 == text.Length || char.IsWhiteSpace(text[index + 1])))
                    return text.Substring(0, index + 1);
                if (text[index] == '\n')
                    return text.Substring(0, index).Trim();
            }
            return text;
        }
    }
}
