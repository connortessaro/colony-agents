namespace AgentBridge.Core
{
    public static class Clock
    {
        public static Json Stamp(ClockSeen seen)
        {
            if (!seen.GameLoaded)
            {
                return Json.Object(
                    ("tick", Json.Null),
                    ("date", Json.Null),
                    ("hour", Json.Null),
                    ("paused", true),
                    ("pausedBy", "no_game"),
                    ("speed", "paused"));
            }
            string? pausedBy = PausedBy(seen);
            return Json.Object(
                ("tick", seen.Tick),
                ("date", seen.Day + " " + seen.Quadrum + " " + seen.Year),
                ("hour", Facts.Round(seen.Hour, 1)),
                ("paused", pausedBy != null),
                ("pausedBy", pausedBy),
                ("speed", seen.Speed));
        }

        private static string? PausedBy(ClockSeen seen)
        {
            if (seen.DialogForcePause)
            {
                return "dialog";
            }
            if (seen.LoadingForcePause)
            {
                return "loading";
            }
            if (seen.Speed == "paused")
            {
                return seen.PausedByAgent ? "agent" : "player";
            }
            return null;
        }
    }
}
