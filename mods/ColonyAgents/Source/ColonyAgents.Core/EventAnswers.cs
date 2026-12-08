using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public abstract record OptionPick;

    public sealed record OptionPicked(OpenEvent Event, int Index) : OptionPick;

    public sealed record OptionRefused(string Reason) : OptionPick;

    public static class EventAnswers
    {
        public static OptionPick Pick(IReadOnlyList<OpenEvent> openEvents, int number, string asked)
        {
            OpenEvent? chosenEvent = openEvents.FirstOrDefault(each => each.Number == number);
            if (chosenEvent == null)
                return new OptionRefused(openEvents.Count == 0
                    ? "there is no open event #" + number + "; no open event is waiting for an answer"
                    : "there is no open event #" + number + ". Open events: " + string.Join(", ", openEvents.Select(each => "#" + each.Number + " " + each.Title)));
            string wanted = asked.Trim();
            int index = chosenEvent.Options.ToList().FindIndex(option => string.Equals(option.Label, wanted, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                return new OptionRefused("event #" + number + " has no option \"" + wanted + "\". Options: " + string.Join(", ", chosenEvent.Options.Select(option => option.Label)));
            EventOption chosen = chosenEvent.Options[index];
            if (chosen.Disabled)
                return new OptionRefused(chosen.DisabledReason.Length > 0
                    ? "the game does not allow " + chosen.Label + " now: " + chosen.DisabledReason
                    : "the game does not allow " + chosen.Label + " now");
            return new OptionPicked(chosenEvent, index);
        }

        public static Done Answered(OptionPicked picked, bool stillOpen)
        {
            string answer = "answered " + picked.Event.Options[picked.Index].Label + " to #" + picked.Event.Number + " " + picked.Event.Title;
            return new Done(stillOpen ? answer + "; the event stays open" : answer);
        }
    }
}
