using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record ColonistMood(string Name, double Mood, double MinorBreak, double MajorBreak, double ExtremeBreak)
    {
        public IReadOnlyList<ThoughtReading> Thoughts { get; init; } = Array.Empty<ThoughtReading>();
        public double? Recreation { get; init; }
        public IReadOnlyList<string> BoredOf { get; init; } = Array.Empty<string>();
    }

    public sealed record RecreationSource(string Label, string Kind);

    public sealed record MoodFacts(IReadOnlyList<ColonistMood> Colonists, IReadOnlyList<RecreationSource> RecreationSources)
    {
        public IReadOnlyList<string> WaitingToInstall { get; init; } = Array.Empty<string>();
    }

    public static class MoodText
    {
        public const string Header = "Moods";
        public const int WorstThoughtsShortLine = 3;
        public const int BestThoughtsShortLine = 1;
        public const double LowRecreation = 0.30;

        public static string Section(MoodFacts? facts)
        {
            if (facts == null)
                return "";
            var text = new StringBuilder(Header + " (a colonist whose mood stays below their minor break threshold can have a mental break; below the major and extreme ones the breaks get worse):");
            foreach (ColonistMood colonist in facts.Colonists)
                text.Append("\n  ").Append(ColonistLine(colonist));
            text.Append("\nRecreation the colony has: ").Append(facts.RecreationSources.Count == 0 ? "none" : string.Join(", ", facts.RecreationSources.GroupBy(source => source.Label).Select(SourceText)));
            if (facts.WaitingToInstall.Count > 0)
                text.Append("\nWaiting to be placed with install: ").Append(string.Join(", ", facts.WaitingToInstall.GroupBy(label => label).Select(Counted)));
            return text.ToString();
        }

        private static string ColonistLine(ColonistMood colonist)
        {
            bool nearBreak = colonist.Mood - colonist.MinorBreak < TroubleRules.NearBreakEndsMargin;
            string line = colonist.Name + ": mood " + Percent(colonist.Mood) + ", breaks below " + Percent(colonist.MinorBreak) + " / " + Percent(colonist.MajorBreak) + " / " + Percent(colonist.ExtremeBreak);
            List<ThoughtReading> moving = colonist.Thoughts.Where(thought => thought.MoodOffset != 0).OrderBy(thought => thought.MoodOffset).ToList();
            List<ThoughtReading> shown = nearBreak ? moving : WeighMost(moving);
            if (shown.Count > 0)
                line += (nearBreak ? ". Near a break, every thought: " : ". Weighs most: ") + string.Join(", ", shown.Select(ThoughtText));
            if (colonist.Recreation is double recreation && recreation < LowRecreation)
                line += ". Recreation " + Percent(recreation) + (colonist.BoredOf.Count > 0 ? ", bored of " + string.Join(", ", colonist.BoredOf) : "");
            return line + ".";
        }

        private static List<ThoughtReading> WeighMost(List<ThoughtReading> moving)
        {
            IEnumerable<ThoughtReading> worst = moving.Where(thought => thought.MoodOffset < 0).Take(WorstThoughtsShortLine);
            IEnumerable<ThoughtReading> best = moving.Where(thought => thought.MoodOffset > 0).Reverse().Take(BestThoughtsShortLine);
            return worst.Concat(best).ToList();
        }

        private static string ThoughtText(ThoughtReading thought)
        {
            string offset = thought.MoodOffset > 0 ? "+" + thought.MoodOffset : thought.MoodOffset.ToString();
            return thought.Label + " " + offset + (thought.Count > 1 ? " (x" + thought.Count + ")" : "");
        }

        private static string SourceText(IGrouping<string, RecreationSource> sameLabel)
        {
            return Counted(sameLabel.Key, sameLabel.Count()) + " (" + sameLabel.First().Kind + ")";
        }

        private static string Counted(IGrouping<string, string> sameLabel)
        {
            return Counted(sameLabel.Key, sameLabel.Count());
        }

        private static string Counted(string label, int count)
        {
            return count == 1 ? label : label + " x" + count;
        }

        private static string Percent(double fraction)
        {
            return (int)Math.Round(fraction * 100, MidpointRounding.AwayFromZero) + "%";
        }
    }
}
