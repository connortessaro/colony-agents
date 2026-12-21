using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record WakeFacts(
        int HealthPercent,
        int HostilesInSight,
        int ColonistsDowned,
        int ColonistDeaths,
        int ColonistsInMentalState,
        int WordsHeard,
        IReadOnlyList<string> StrongThoughts)
    {
        public int FiresInSight { get; init; }
        public int FiresNearTheColony { get; init; }
    }

    public static class PawnWakeReasons
    {
        public const int StrongThoughtMoodOffset = 10;
        public const long MostEarlyWakesMillisecondsApart = 2000;
        public const string FireNearTheColonyWentOut = "the fire near the colony went out";

        public static string? Between(WakeFacts before, WakeFacts after)
        {
            if (after.ColonistDeaths > before.ColonistDeaths)
                return "a colonist died";
            if (after.ColonistsDowned > before.ColonistsDowned)
                return "a colonist went down";
            if (after.HealthPercent < before.HealthPercent)
                return "my health fell from " + before.HealthPercent + "% to " + after.HealthPercent + "%";
            if (after.HostilesInSight > before.HostilesInSight)
                return "a new hostile is in sight";
            if (before.FiresInSight == 0 && after.FiresInSight > 0)
                return "a fire is burning in sight";
            if (before.FiresNearTheColony == 0 && after.FiresNearTheColony > 0)
                return "a fire is burning near the colony";
            if (before.FiresNearTheColony > 0 && after.FiresNearTheColony == 0)
                return FireNearTheColonyWentOut;
            if (after.ColonistsInMentalState > before.ColonistsInMentalState)
                return "a colonist had a mental break";
            if (after.WordsHeard > before.WordsHeard)
                return "someone spoke to me";
            string? newThought = after.StrongThoughts.FirstOrDefault(thought => !before.StrongThoughts.Contains(thought));
            if (newThought != null)
                return "a strong feeling: " + newThought;
            return null;
        }

        public static IReadOnlyList<string> StrongThoughts(IEnumerable<ThoughtReading> thoughts)
        {
            return thoughts
                .Where(thought => Math.Abs(thought.MoodOffset) >= StrongThoughtMoodOffset)
                .Select(thought => thought.Label)
                .ToList();
        }

        public static bool MayWakeEarly(bool callInFlight, long nowMilliseconds, long? lastEarlyWakeMilliseconds)
        {
            if (callInFlight)
                return false;
            return lastEarlyWakeMilliseconds == null || nowMilliseconds - lastEarlyWakeMilliseconds.Value >= MostEarlyWakesMillisecondsApart;
        }
    }
}
