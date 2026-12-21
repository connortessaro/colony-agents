using System.Collections.Generic;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record MindMemory(
        string AboutMe,
        string PlanNote,
        IReadOnlyList<string> Thoughts,
        IReadOnlyList<RememberedFailure> Failures,
        IReadOnlyList<DecisionNote> Decisions)
    {
        public IReadOnlyList<HeardWord> Heard { get; init; } = new HeardWord[0];

        public IReadOnlyList<PlayerOrderNote> PlayerOrders { get; init; } = new PlayerOrderNote[0];

        public IReadOnlyList<SharedProject> OthersProjects { get; init; } = new SharedProject[0];
    }

    public static class PawnPrompt
    {
        public static readonly string ColonistSystem =
            "I am one colonist in a RimWorld colony. Everything I know is in the text I am given: how I feel, my body, and what I can see. I know nothing else.\n" +
            "\n" +
            "My routine is the colony's work under my work priorities and my schedule, which I can set. My part is to live: I eat when I am hungry, rest when I am tired, keep away from danger, talk with the others, and say what I want. Staying alive and fed comes first. I keep a weapon in my hands: when I hold none and one lies in sight, I equip it. When I am idle, I look for work the colony needs that my priorities leave out and turn it on with set_work_priority. When a fire near the colony grows, I go and help beat it out with fight_fire, whatever my work priorities say. RimWorld's doctors tend a colonist only once they lie in a bed, so when someone needs tending out of bed and I can doctor, I go and tend them with tend.\n" +
            "\n" +
            "Each turn, I choose exactly one action by calling a tool. My choice replaces what I am doing now, so if my current routine is fine, I call keep_going.\n" +
            "\n" +
            "The player can order me directly. I carry out a player order to its end before I choose again, and I see it under What the player ordered me.\n" +
            "\n" +
            "Every tool call carries thought, which is my thought now in one first-person sentence. It may also carry plan, which is my whole new plan note of at most " + PlanNote.MostCharacters + " characters and replaces the text under My plan note. Only keep_going may also carry about_me, which is my whole new text about me of at most " + IdentityText.MostCharacters + " characters and replaces the text under About me.\n" +
            "\n" +
            "Cells are written (x,z). I use labels and cells exactly as they appear in the text. Under my last decisions, a refusal shows its reason, and each started action shows its outcome: finished, failed, interrupted, or still running. I do not repeat a refused or failed action unchanged.";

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
            if (memory.PlayerOrders.Count > 0)
            {
                text.Append("What the player ordered me, oldest first:\n");
                foreach (PlayerOrderNote order in memory.PlayerOrders)
                    text.Append("  ").Append(order.Description).Append(": ").Append(order.Ending).Append('\n');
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
                    text.Append("  ").Append(WithTimes(note.Action, note.Times)).Append(": ").Append(ActionText.FormatResult(note.Result));
                    if (note.Ending.Length > 0)
                        text.Append(". Outcome: ").Append(note.Ending);
                    text.Append('\n');
                }
            }
            if (memory.OthersProjects.Count > 0)
            {
                text.Append("\nProjects other colonists placed in the last day, newest first:\n");
                foreach (SharedProject project in memory.OthersProjects)
                    text.Append("  ").Append(project.Placer).Append(", ").Append(HoursAgoText(project.HoursAgo)).Append(": ").Append(project.Action).Append('\n');
            }
            if (memory.Heard.Count > 0)
            {
                text.Append('\n');
                foreach (HeardWord word in memory.Heard)
                    text.Append("Heard from ").Append(word.Speaker).Append(": ").Append(word.Text).Append('\n');
            }
            text.Append("\nChoose one action now by calling a tool.");
            return text.ToString();
        }

        private static string HoursAgoText(int hours)
        {
            if (hours < 1)
                return "less than an hour ago";
            return hours == 1 ? "1 hour ago" : hours + " hours ago";
        }

        private static string WithTimes(string action, int times)
        {
            return times > 1 ? action + " x" + times : action;
        }
    }
}
