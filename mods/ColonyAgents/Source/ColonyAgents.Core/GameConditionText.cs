using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record GameConditionReading(string DefName, string Label, int? HoursLeft)
    {
        public bool Good { get; init; }
    }

    public static class GameConditionText
    {
        private const string NoSunlight = "no sunlight: solar panels give no power and crops stop growing until it ends; nothing to fix";
        private const string MoodsDrop = "moods drop for those it affects; keep moods up with good meals, rest and recreation";

        private static readonly Dictionary<string, string> HintsByDefName = new Dictionary<string, string>
        {
            ["ColdSnap"] = "build heaters, dress colonists in warm clothes and keep them indoors",
            ["HeatWave"] = "build coolers in the rooms colonists sleep and work in, and keep them indoors",
            ["ToxicFallout"] = "keep everyone indoors under a roof until it ends",
            ["ToxicSpewer"] = "keep everyone indoors under a roof until it ends",
            ["VolcanicWinter"] = "less sun and colder for weeks: crops grow slower, so store food and build heaters",
            ["SolarFlare"] = "power is out until it ends; nothing to fix",
            ["Eclipse"] = NoSunlight,
            ["SunBlocker"] = NoSunlight,
            ["PsychicDrone"] = MoodsDrop,
            ["PsychicDroner"] = MoodsDrop,
            ["Flashstorm"] = "lightning starts fires; keep colonists indoors and give Firefighting work",
        };

        public static string Cause(GameConditionReading condition)
        {
            string cause = condition.Label + ", " + TimeLeft(condition.HoursLeft);
            if (HintsByDefName.TryGetValue(condition.DefName, out string? hint))
                return cause + ": " + hint;
            return cause;
        }

        private static string TimeLeft(int? hoursLeft)
        {
            if (hoursLeft == null)
                return "permanent";
            int hours = hoursLeft.Value;
            if (hours < 1)
                return "less than 1 hour left";
            if (hours < 24)
                return "about " + hours + (hours == 1 ? " hour" : " hours") + " left";
            int days = hours / 24;
            return "about " + days + (days == 1 ? " day" : " days") + " left";
        }
    }
}
