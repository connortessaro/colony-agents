using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ColonyAgents.Core
{
    public sealed record EventOption(string Label)
    {
        public bool Disabled { get; init; }
        public string DisabledReason { get; init; } = "";
    }

    public sealed record OpenEvent(int Number, string Title, string Text, IReadOnlyList<EventOption> Options, int? HoursLeft);

    public sealed record RecentLetter(string Title, int HoursAgo);

    public static class EventsText
    {
        public const int MostTextCharacters = 450;
        public const int MostRecentLetters = 5;
        private const int HoursPerDay = 24;

        public static string Section(IReadOnlyList<OpenEvent> events, IReadOnlyList<RecentLetter> recentLetters)
        {
            var text = new StringBuilder();
            text.Append("Events waiting for my answer:\n");
            if (events.Count == 0)
                text.Append("  none\n");
            foreach (OpenEvent each in events)
                AppendEvent(text, each);
            text.Append("Recent letters, newest last: ");
            text.Append(recentLetters.Count == 0
                ? "none"
                : string.Join("; ", recentLetters.TakeLast(MostRecentLetters).Select(letter => letter.Title + " (" + Ago(letter.HoursAgo) + ")")));
            text.Append('\n');
            return text.ToString();
        }

        public static string ShortText(string letterText)
        {
            string oneLine = Regex.Replace(letterText, @"\s+", " ").Trim();
            return SafeText.Cap(oneLine, MostTextCharacters);
        }

        private static void AppendEvent(StringBuilder text, OpenEvent each)
        {
            text.Append("  #").Append(each.Number).Append(' ').Append(each.Title);
            if (each.HoursLeft != null)
                text.Append(" (expires in ").Append(Hours(each.HoursLeft.Value)).Append(')');
            text.Append(": ").Append(each.Text);
            text.Append(" Options: ").Append(string.Join(", ", each.Options.Select(OptionText))).Append('\n');
        }

        private static string OptionText(EventOption option)
        {
            if (!option.Disabled)
                return option.Label;
            return option.DisabledReason.Length > 0 ? option.Label + " (not allowed now: " + option.DisabledReason + ")" : option.Label + " (not allowed now)";
        }

        private static string Hours(int hours)
        {
            if (hours < 1)
                return "less than an hour";
            return hours == 1 ? "1 hour" : hours + " hours";
        }

        private static string Ago(int hours)
        {
            if (hours < 1)
                return "just now";
            if (hours < HoursPerDay)
                return Hours(hours) + " ago";
            int days = hours / HoursPerDay;
            return days == 1 ? "1 day ago" : days + " days ago";
        }
    }
}
