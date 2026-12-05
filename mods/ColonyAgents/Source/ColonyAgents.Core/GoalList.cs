using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public enum GoalTerm
    {
        Long,
        Short,
    }

    public enum GoalEnding
    {
        Done,
        Dropped,
    }

    public sealed record Goal(int Number, GoalTerm Term, string Text, string DoneWhen, int SetOnDay);

    public sealed record GoalChange(Goal Goal, GoalEnding? Ending, string Note, int Day);

    public sealed class GoalList
    {
        public const int MostLong = 3;
        public const int MostShort = 5;
        public const int MostTextCharacters = 160;
        private const int GoalCharactersInRefusal = 50;

        private readonly List<Goal> open = new List<Goal>();

        public IReadOnlyList<Goal> Open => open;

        public int NextNumber { get; private set; } = 1;

        public void Restore(IEnumerable<Goal> saved, int nextNumber)
        {
            open.Clear();
            open.AddRange(saved);
            NextNumber = Math.Max(nextNumber, open.Count == 0 ? 1 : open.Max(goal => goal.Number) + 1);
        }

        public ActionResult Set(SetGoal order, int today, out GoalChange? change)
        {
            change = null;
            List<Goal> sameTerm = open.Where(goal => goal.Term == order.Term).ToList();
            int most = order.Term == GoalTerm.Long ? MostLong : MostShort;
            if (sameTerm.Count >= most)
                return new Refused("there are already " + most + " open " + TermName(order.Term) + " goals, the most I keep: "
                    + string.Join("; ", sameTerm.Select(goal => "#" + goal.Number + " " + SafeText.Cap(goal.Text, GoalCharactersInRefusal)))
                    + ". Close one with close_goal first");
            var goal = new Goal(NextNumber, order.Term, SafeText.CleanAndCut(order.Text, MostTextCharacters), SafeText.CleanAndCut(order.DoneWhen, MostTextCharacters), today);
            NextNumber++;
            open.Add(goal);
            change = new GoalChange(goal, null, "", today);
            return new Done("set " + TermName(goal.Term) + " goal #" + goal.Number + ": " + goal.Text + ". Done when: " + goal.DoneWhen);
        }

        public ActionResult Close(CloseGoal order, int today, out GoalChange? change)
        {
            change = null;
            Goal? goal = open.FirstOrDefault(each => each.Number == order.Number);
            if (goal == null)
                return new Refused("there is no open goal #" + order.Number + ". Open goals: "
                    + (open.Count == 0 ? "none" : string.Join(", ", open.Select(each => "#" + each.Number))));
            open.Remove(goal);
            string note = SafeText.CleanAndCut(order.Note, MostTextCharacters);
            change = new GoalChange(goal, order.Ending, note, today);
            string how = order.Ending == GoalEnding.Done ? "closed goal #" + goal.Number + " as done" : "dropped goal #" + goal.Number;
            return new Done(how + (note.Length > 0 ? ": " + note : ""));
        }

        public static string Section(IReadOnlyList<Goal> goals, int today)
        {
            var text = new StringBuilder("My goals:\n");
            AppendTerm(text, goals, GoalTerm.Long, today, "none. I set one for the season with set_goal.");
            AppendTerm(text, goals, GoalTerm.Short, today, "none. I set one or two for the next day or two with set_goal.");
            return text.ToString().TrimEnd('\n');
        }

        public static string TermName(GoalTerm term)
        {
            return term == GoalTerm.Long ? "long-term" : "short-term";
        }

        private static void AppendTerm(StringBuilder text, IReadOnlyList<Goal> goals, GoalTerm term, int today, string whenNone)
        {
            List<Goal> ofTerm = goals.Where(goal => goal.Term == term).ToList();
            string heading = term == GoalTerm.Long ? "  Long-term:" : "  Short-term:";
            if (ofTerm.Count == 0)
            {
                text.Append(heading).Append(' ').Append(whenNone).Append('\n');
                return;
            }
            text.Append(heading).Append('\n');
            foreach (Goal goal in ofTerm)
                text.Append("    #").Append(goal.Number).Append(' ').Append(goal.Text.TrimEnd('.')).Append(". Done when: ").Append(goal.DoneWhen.TrimEnd('.'))
                    .Append(". Set day ").Append(goal.SetOnDay).Append(", ").Append(Age(today - goal.SetOnDay)).Append(".\n");
        }

        private static string Age(int days)
        {
            if (days <= 0)
                return "today";
            return days == 1 ? "1 day ago" : days + " days ago";
        }
    }
}
