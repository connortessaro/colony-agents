using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record RememberedFailure(string Action, string Reason, int Count, int LastTick);

    public sealed class FailureMemory
    {
        public const int TicksRemembered = CallsPerDay.TicksPerDay;
        public const int MostRemembered = 8;

        private readonly List<RememberedFailure> failures = new List<RememberedFailure>();

        public IReadOnlyList<RememberedFailure> All => failures;

        public void Remember(string action, string reason, int tick)
        {
            failures.RemoveAll(failure => !StillRemembered(failure, tick));
            string cleanAction = CleanAction(action);
            int count = 1;
            int known = failures.FindIndex(failure => failure.Action == cleanAction);
            if (known >= 0)
            {
                count = failures[known].Count + 1;
                failures.RemoveAt(known);
            }
            Keep(new RememberedFailure(cleanAction, reason, count, tick));
        }

        public void Forget(string action)
        {
            string cleanAction = CleanAction(action);
            failures.RemoveAll(failure => failure.Action == cleanAction);
        }

        public IReadOnlyList<RememberedFailure> Current(int tick)
        {
            return failures.Where(failure => StillRemembered(failure, tick)).ToList();
        }

        public void AddSaved(IEnumerable<RememberedFailure> saved)
        {
            foreach (RememberedFailure failure in saved)
                Keep(failure with { Count = Math.Max(1, failure.Count) });
        }

        private void Keep(RememberedFailure failure)
        {
            failures.Add(failure with
            {
                Action = CleanAction(failure.Action),
                Reason = SafeText.Cap(SafeText.WithoutInvalidXml(failure.Reason), RecentDecisions.MostResultCharacters),
            });
            while (failures.Count > MostRemembered)
                failures.RemoveAt(0);
        }

        private static bool StillRemembered(RememberedFailure failure, int tick)
        {
            return tick - failure.LastTick < TicksRemembered;
        }

        private static string CleanAction(string action)
        {
            return SafeText.Cap(SafeText.WithoutInvalidXml(action), RecentDecisions.MostActionCharacters);
        }
    }
}
