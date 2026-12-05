using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record Trouble(string Key, string Cause, bool CanBegin = true);

    public sealed class TroubleWatch
    {
        private List<Trouble> active = new List<Trouble>();

        public IReadOnlyList<Trouble> Active => active;

        public OwedTurn OwedTurn { get; } = new OwedTurn();

        public IReadOnlyList<Trouble> See(IReadOnlyList<Trouble> troublesNow)
        {
            var activeKeys = new HashSet<string>(active.Select(trouble => trouble.Key));
            List<Trouble> stillActive = troublesNow.Where(trouble => trouble.CanBegin || activeKeys.Contains(trouble.Key)).ToList();
            List<Trouble> begun = stillActive.Where(trouble => !activeKeys.Contains(trouble.Key)).ToList();
            active = stillActive;
            if (begun.Count > 0)
                OwedTurn.Owe();
            if (active.Count == 0)
                OwedTurn.Forget();
            return begun;
        }
    }
}
