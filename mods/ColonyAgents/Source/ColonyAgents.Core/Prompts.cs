using System.Collections.Generic;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record DecisionNote(string Action, string Result, string Ending = "");

    public static class Prompts
    {
        public const string ColonistSystem =
            "You are one colonist in a RimWorld colony. Everything you know is in the text you are given: how you feel, your body, and what you can see. You know nothing else.\n" +
            "\n" +
            "Each turn, choose exactly one action by calling a tool. Your choice replaces what you are doing now, so if your current routine is fine, call keep_going.\n" +
            "\n" +
            "Staying alive and fed comes first. Eat when you are hungry, rest when you are tired, and keep away from danger. Cells are written (x,z). Use labels and cells exactly as they appear in the text. Under your last decisions, a refusal shows its reason, and each started action shows its outcome: finished, failed, interrupted, or still running. Do not repeat a refused or failed action unchanged.";

        public static string UserMessage(string perception, IReadOnlyList<DecisionNote> recent, string planNote = "")
        {
            var text = new StringBuilder();
            text.Append(perception.TrimEnd('\n', '\r'));
            text.Append("\n\n");
            if (planNote.Length > 0)
                text.Append("Your plan note:\n").Append(planNote).Append("\n\n");
            if (recent.Count == 0)
            {
                text.Append("You have not decided anything yet.\n");
            }
            else
            {
                text.Append("Your last decisions, oldest first:\n");
                foreach (DecisionNote note in recent)
                {
                    text.Append("  ").Append(note.Action).Append(": ").Append(note.Result);
                    if (note.Ending.Length > 0)
                        text.Append(". Outcome: ").Append(note.Ending);
                    text.Append('\n');
                }
            }
            text.Append("\nChoose one action now by calling a tool.");
            return text.ToString();
        }
    }
}
