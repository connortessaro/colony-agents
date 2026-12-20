using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record SpeechFacts(bool SameMap, bool HearerIsFreeColonist, bool HearerIsSpeaker, float CellsAway);

    public sealed record HeardWord(string Speaker, string Text);

    public static class SpeechRules
    {
        public const int MostCharacters = 200;
        public const float MostCellsAway = 20f;

        public static string Cut(string text)
        {
            return SafeText.CleanAndCut(text, MostCharacters);
        }

        public static string NoOneNamed(string asked)
        {
            return "no one named " + asked + " is on any map";
        }

        public static string SeveralNamed(string asked, IReadOnlyList<string> names)
        {
            return "several people match " + asked + ": " + string.Join(", ", names) + ". Use the whole name";
        }

        public static string? Refusal(string hearer, SpeechFacts facts)
        {
            if (facts.HearerIsSpeaker)
                return "you cannot talk to yourself; say is for another colonist";
            if (!facts.HearerIsFreeColonist)
                return hearer + " is not a free colonist, so say does not reach them";
            if (!facts.SameMap)
                return hearer + " is on another map and cannot hear you";
            if (facts.CellsAway > MostCellsAway)
                return hearer + " is " + (int)facts.CellsAway + " cells away; you can talk to someone at most " + (int)MostCellsAway + " cells away";
            return null;
        }

        public static string Said(string hearer)
        {
            return hearer + " hears it in their next turn; your job goes on";
        }
    }

    public sealed class HeardWords
    {
        public const int MostRemembered = 3;

        private readonly List<HeardWord> words = new List<HeardWord>();

        public int Count => words.Count;

        public IReadOnlyList<HeardWord> All => words;

        public void Add(string speaker, string text)
        {
            string kept = SpeechRules.Cut(text);
            if (kept.Length == 0 || words.Contains(new HeardWord(speaker, kept)))
                return;
            words.Add(new HeardWord(speaker, kept));
            while (words.Count > MostRemembered)
                words.RemoveAt(0);
        }

        public IReadOnlyList<HeardWord> TakeAll()
        {
            List<HeardWord> taken = words.ToList();
            words.Clear();
            return taken;
        }
    }
}
