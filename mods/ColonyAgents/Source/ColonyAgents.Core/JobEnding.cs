namespace ColonyAgents.Core
{
    public static class JobEnding
    {
        public const string StillRunning = "still running";

        public const string NotKnownAfterLoad = "not known, the game was saved and loaded while it ran";

        public static string Describe(string conditionName)
        {
            switch (conditionName)
            {
                case "Succeeded": return "finished";
                case "Incompletable": return "failed, it could not be completed";
                case "InterruptOptional":
                case "InterruptForced": return "interrupted by something else";
                case "QueuedNoLongerValid": return "dropped, it was no longer valid";
                case "ErroredPather": return "failed, it could not find a path";
                case "Errored": return "failed with an error";
                default: return "ended: " + conditionName;
            }
        }
    }
}
