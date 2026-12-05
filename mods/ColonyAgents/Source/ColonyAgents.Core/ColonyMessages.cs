using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record MessageToOverseer(string Colonist, string Text, int Tick);

    public sealed record ToldOverseer(string Colonist, string Text, int HoursAgo);

    public sealed class MessagesToOverseer
    {
        public const int MostKept = 5;
        public const int TicksPerHour = 2500;
        public const int ShownForTicks = 24 * TicksPerHour;
        public const int TicksBetweenUrgentTurns = TicksPerHour;
        public const string Header = "Colonists told me:";

        private readonly List<MessageToOverseer> kept = new List<MessageToOverseer>();
        private int? lastUrgentTurnTick;

        private readonly OwedTurn owedTurn = new OwedTurn();

        public bool TurnOwed => owedTurn.IsOwed;

        public ActionResult Add(string colonist, string text, bool urgent, int tick)
        {
            string cut = SpeechRules.Cut(text);
            if (cut.Length == 0)
                return new Refused("there is nothing to tell: the text is empty");
            if (kept.Any(message => message.Colonist == colonist && message.Text == cut && tick - message.Tick < ShownForTicks))
                return new Refused("you already told the overseer that; it reads it at its next turn");
            kept.Add(new MessageToOverseer(colonist, cut, tick));
            while (kept.Count > MostKept)
                kept.RemoveAt(0);
            if (!urgent)
                return new Done("the overseer reads it at its next turn; your job goes on");
            if (lastUrgentTurnTick != null && tick - lastUrgentTurnTick.Value < TicksBetweenUrgentTurns)
                return new Done("the overseer was called for something urgent less than an hour ago, so it reads it at its next turn; your job goes on");
            lastUrgentTurnTick = tick;
            owedTurn.Owe();
            return new Done("the overseer reads it now; your job goes on");
        }

        public void TurnTaken()
        {
            owedTurn.Taken();
        }

        public void TurnFailed()
        {
            owedTurn.Failed();
        }

        public IReadOnlyList<ToldOverseer> Recent(int now)
        {
            return kept
                .Where(message => now - message.Tick < ShownForTicks)
                .Select(message => new ToldOverseer(message.Colonist, message.Text, (now - message.Tick) / TicksPerHour))
                .ToList();
        }

        public static string Section(IReadOnlyList<ToldOverseer> messages)
        {
            if (messages.Count == 0)
                return "";
            var text = new StringBuilder();
            text.Append(Header).Append('\n');
            foreach (ToldOverseer message in messages)
                text.Append("  ").Append(message.Colonist).Append(", ").Append(HoursAgo(message.HoursAgo)).Append(": ").Append(message.Text).Append('\n');
            return text.ToString();
        }

        private static string HoursAgo(int hours)
        {
            if (hours == 0)
                return "less than an hour ago";
            return hours == 1 ? "1 hour ago" : hours + " hours ago";
        }
    }

    public static class TellRules
    {
        public const string OverseerSpeaker = "the overseer";
        private static readonly string[] WordsForEveryone = { "everyone", "all", "everybody" };

        public static bool TryHearers(string to, IReadOnlyList<string> colonists, out IReadOnlyList<string> hearers, out string refusal)
        {
            refusal = "";
            if (colonists.Count == 0)
            {
                hearers = colonists;
                refusal = "there is no colonist to tell";
                return false;
            }
            if (WordsForEveryone.Contains(to.Trim().ToLowerInvariant()))
            {
                hearers = colonists;
                return true;
            }
            hearers = NameMatching.Matching(to, colonists);
            if (hearers.Count == 1)
                return true;
            if (hearers.Count == 0)
                refusal = "there is no colonist named " + to + ". Colonists: " + string.Join(", ", colonists) + ", or everyone";
            else
                refusal = "several colonists match " + to + ": " + string.Join(", ", hearers) + ". Use the whole name";
            return false;
        }

        public static string Told(IReadOnlyList<string> hearers)
        {
            return string.Join(", ", hearers) + " hear it in their next turn";
        }
    }
}
