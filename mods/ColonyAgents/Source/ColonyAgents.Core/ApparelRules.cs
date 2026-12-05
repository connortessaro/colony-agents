using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public abstract record PolicyPick;

    public sealed record PolicyFound(string Label) : PolicyPick;

    public sealed record PolicyToMake(string Label) : PolicyPick;

    public sealed record PolicyRefused(string Reason) : PolicyPick;

    public static class ApparelRules
    {
        public const int MostItemsNamed = 12;

        public static PolicyPick PickToDress(string asked, IReadOnlyList<string> policies)
        {
            string? found = policies.FirstOrDefault(policy => NameMatching.Same(asked, policy));
            if (found != null)
                return new PolicyFound(found);
            return new PolicyRefused("there is no apparel policy named " + asked + ". Apparel policies: " + string.Join(", ", policies) + "; apparel_policy makes a new one");
        }

        public static PolicyPick PickToChange(string asked, IReadOnlyList<string> policies)
        {
            string? found = policies.FirstOrDefault(policy => NameMatching.Same(asked, policy));
            return found != null ? new PolicyFound(found) : new PolicyToMake(asked.Trim());
        }

        public static string Dressed(IReadOnlyList<string> colonists, string policy)
        {
            return string.Join(", ", colonists) + " now follow the apparel policy " + policy + "; they change clothes when idle, using apparel that lies in the stockpiles";
        }

        public static string PolicyNow(string policy, bool made, IReadOnlyList<string> allowed, IReadOnlyList<string> refused)
        {
            return (made ? "made the apparel policy " + policy + "; it" : policy) + " now allows " + Allows(allowed, refused);
        }

        private static string Allows(IReadOnlyList<string> allowed, IReadOnlyList<string> refused)
        {
            if (refused.Count == 0)
                return "all apparel";
            if (allowed.Count == 0)
                return "no apparel";
            return allowed.Count <= refused.Count ? "only " + Listed(allowed) : "all apparel but " + Listed(refused);
        }

        private static string Listed(IReadOnlyList<string> labels)
        {
            string shown = string.Join(", ", labels.Take(MostItemsNamed));
            return labels.Count > MostItemsNamed ? shown + ", and " + (labels.Count - MostItemsNamed) + " more" : shown;
        }
    }
}
