using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class ChoiceLetters
    {
        private const int TicksPerHour = 2500;
        private static readonly FieldInfo OptionTextField = typeof(DiaOption).GetField("text", BindingFlags.Instance | BindingFlags.NonPublic)!;
        private static readonly FieldInfo WindowNodeField = typeof(Dialog_NodeTree).GetField("curNode", BindingFlags.Instance | BindingFlags.NonPublic)!;

        private sealed record ShownChoices(ChoiceLetter Letter, List<DiaOption> Options);

        public static List<int> OpenNumbers()
        {
            return OpenLetters().Select(letter => letter.ID).ToList();
        }

        public static bool WindowHoldsTheGame()
        {
            return Find.WindowStack.WindowsForcePause
                && Find.WindowStack.Windows.Any(window => window is Dialog_NodeTree)
                && OpenLetters().Any();
        }

        public static List<OpenEvent> OpenEvents()
        {
            return OpenLetters().Select(letter => Describe(Shown(letter))).ToList();
        }

        public static List<RecentLetter> RecentLetters()
        {
            HashSet<Letter> open = OpenLetters().ToHashSet<Letter>();
            int now = Find.TickManager.TicksGame;
            return Find.LetterStack.LettersListForReading
                .Where(letter => !open.Contains(letter))
                .TakeLast(EventsText.MostRecentLetters)
                .Select(letter => new RecentLetter(Plain(letter.Label), (now - letter.arrivalTick) / TicksPerHour))
                .ToList();
        }

        public static ActionResult Answer(AnswerEvent answer)
        {
            List<ShownChoices> open = OpenLetters().Select(Shown).ToList();
            OptionPick pick = EventAnswers.Pick(open.Select(Describe).ToList(), answer.Event, answer.Option);
            if (pick is OptionRefused refused)
                return new Refused(refused.Reason);
            var picked = (OptionPicked)pick;
            ShownChoices chosen = open.Single(each => each.Letter.ID == picked.Event.Number);
            chosen.Options[picked.Index].action?.Invoke();
            bool stillOpen = Find.LetterStack.LettersListForReading.Contains(chosen.Letter);
            if (!stillOpen)
                CloseWindowsOf(chosen.Letter);
            return EventAnswers.Answered(picked, stillOpen);
        }

        private static IEnumerable<ChoiceLetter> OpenLetters()
        {
            return Find.LetterStack.LettersListForReading
                .OfType<ChoiceLetter>()
                .Where(letter => !IsNews(letter) && letter.CanShowInLetterStack);
        }

        private static bool IsNews(ChoiceLetter letter)
        {
            return letter is StandardLetter || letter is NewQuestLetter || letter is DeathLetter || letter is ChoiceLetter_GameEnded || letter is ChoiceLetter_EntityDiscovered;
        }

        private static ShownChoices Shown(ChoiceLetter letter)
        {
            return new ShownChoices(letter, letter.Choices.Where(option => !OnlyMovesTheView(option)).ToList());
        }

        private static bool OnlyMovesTheView(DiaOption option)
        {
            string label = OptionLabel(option);
            return option.hyperlink.def != null
                || label == "JumpToLocation".Translate().Resolve()
                || label.StartsWith("ViewRelatedQuest".Translate().Resolve())
                || label.StartsWith("ViewQuest".Translate().Resolve());
        }

        private static OpenEvent Describe(ShownChoices shown)
        {
            ChoiceLetter letter = shown.Letter;
            int? hoursLeft = letter.TimeoutActive ? Math.Max(0, (letter.disappearAtTick - Find.TickManager.TicksGame) / TicksPerHour) : null;
            return new OpenEvent(
                letter.ID,
                Plain(letter.Label),
                EventsText.ShortText(Plain(letter.Text)),
                shown.Options.Select(option => new EventOption(OptionLabel(option)) { Disabled = option.disabled, DisabledReason = option.disabledReason?.StripTags() ?? "" }).ToList(),
                hoursLeft);
        }

        private static string OptionLabel(DiaOption option)
        {
            return ((string?)OptionTextField.GetValue(option) ?? "").StripTags();
        }

        private static string Plain(TaggedString text)
        {
            return text.Resolve().StripTags();
        }

        private static void CloseWindowsOf(ChoiceLetter letter)
        {
            foreach (Dialog_NodeTree window in Find.WindowStack.Windows.OfType<Dialog_NodeTree>().ToList())
            {
                if (WindowNodeField.GetValue(window) is DiaNode node && node.text.RawText == letter.Text.RawText)
                    window.Close(doCloseSound: false);
            }
        }
    }
}
