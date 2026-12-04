using System.Collections.Generic;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record DecisionNote(string Action, string Result, string Ending = "", int Times = 1);

    public sealed record MindMemory(
        string AboutMe,
        string PlanNote,
        IReadOnlyList<string> Thoughts,
        IReadOnlyList<RememberedFailure> Failures,
        IReadOnlyList<DecisionNote> Decisions);

    public static class Prompts
    {
        public const string ColonistSystem =
            "You are one colonist in a RimWorld colony. Everything you know is in the text you are given: how you feel, your body, and what you can see. You know nothing else.\n" +
            "\n" +
            "Each turn, choose exactly one action by calling a tool. Your choice replaces what you are doing now, so if your current routine is fine, call keep_going.\n" +
            "\n" +
            "Staying alive and fed comes first. Eat when you are hungry, rest when you are tired, and keep away from danger. Cells are written (x,z). Use labels and cells exactly as they appear in the text. Under your last decisions, a refusal shows its reason, and each started action shows its outcome: finished, failed, interrupted, or still running. Do not repeat a refused or failed action unchanged.";

        public static string UserMessage(string perception, MindMemory memory)
        {
            var text = new StringBuilder();
            text.Append(perception.TrimEnd('\n', '\r'));
            text.Append("\n\n");
            if (memory.AboutMe.Length > 0)
                text.Append("About me:\n").Append(memory.AboutMe).Append("\n\n");
            if (memory.PlanNote.Length > 0)
                text.Append("My plan note:\n").Append(memory.PlanNote).Append("\n\n");
            if (memory.Thoughts.Count > 0)
            {
                text.Append("My last thoughts, oldest first:\n");
                foreach (string thought in memory.Thoughts)
                    text.Append("  ").Append(thought).Append('\n');
                text.Append('\n');
            }
            if (memory.Failures.Count > 0)
            {
                text.Append("What did not work lately:\n");
                foreach (RememberedFailure failure in memory.Failures)
                    text.Append("  ").Append(WithTimes(failure.Action, failure.Count)).Append(": ").Append(failure.Reason).Append('\n');
                text.Append('\n');
            }
            if (memory.Decisions.Count == 0)
            {
                text.Append("I have not decided anything yet.\n");
            }
            else
            {
                text.Append("My last decisions, oldest first:\n");
                foreach (DecisionNote note in memory.Decisions)
                {
                    text.Append("  ").Append(WithTimes(note.Action, note.Times)).Append(": ").Append(note.Result);
                    if (note.Ending.Length > 0)
                        text.Append(". Outcome: ").Append(note.Ending);
                    text.Append('\n');
                }
            }
            text.Append("\nChoose one action now by calling a tool.");
            return text.ToString();
        }

        private static string WithTimes(string action, int times)
        {
            return times > 1 ? action + " x" + times : action;
        }
    }
}
