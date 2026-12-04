namespace ColonyAgents.Core
{
    public enum GearKind { Weapon, Apparel }

    public sealed record GearFacts(GearKind Kind, string Label, int CellX, int CellZ)
    {
        public bool Reachable { get; init; } = true;
        public bool Forbidden { get; init; }
        public bool ClaimedByOther { get; init; }
        public bool Burning { get; init; }
        public bool IncapableOfViolence { get; init; }
        public bool IncapableOfShooting { get; init; }
        public bool CannotManipulate { get; init; }
        public bool MissingBodyParts { get; init; }
        public bool WouldReplaceLockedApparel { get; init; }
        public string GameRefusal { get; init; } = "";
    }

    public static class GearRules
    {
        public static string NoneFound(GearKind kind, string label)
        {
            return "there is no " + KindWord(kind) + " named " + label + " on the map that you have seen";
        }

        public static string AlreadyHave(GearKind kind, string label)
        {
            return kind == GearKind.Weapon ? "you already hold the " + label : "you already wear the " + label;
        }

        public static string? Refusal(GearFacts facts)
        {
            string item = "the " + facts.Label + " at (" + facts.CellX + "," + facts.CellZ + ")";
            if (facts.IncapableOfViolence)
                return "you are incapable of violence, so you cannot take up a weapon";
            if (facts.IncapableOfShooting)
                return "you are incapable of shooting, so you cannot take up a ranged weapon";
            if (facts.CannotManipulate)
                return "your hands cannot hold anything";
            if (facts.MissingBodyParts)
                return "you are missing the body parts to wear " + item;
            if (!facts.Reachable)
                return "you cannot reach " + item;
            if (facts.Forbidden)
                return item + " is forbidden";
            if (facts.ClaimedByOther)
                return "someone else has already claimed " + item;
            if (facts.Burning)
                return item + " is burning";
            if (facts.WouldReplaceLockedApparel)
                return "wearing " + item + " would replace clothing that is locked on you";
            if (facts.GameRefusal.Length > 0)
                return "the game does not let you use " + item + ": " + facts.GameRefusal.TrimEnd('.');
            return null;
        }

        public static string Started(GearFacts facts)
        {
            string verb = facts.Kind == GearKind.Weapon ? "going to equip the " : "going to put on the ";
            return verb + facts.Label + " at (" + facts.CellX + "," + facts.CellZ + ")";
        }

        private static string KindWord(GearKind kind)
        {
            return kind == GearKind.Weapon ? "weapon" : "clothing";
        }
    }
}
