namespace ColonyAgents.Core
{
    public enum AttackStyle { Melee, Ranged }

    public sealed record HeldWeapon(string Label, bool IsRanged, bool HasAmmo);

    public static class FightRules
    {
        public static string? DraftRefusal(bool drafted, bool canBeDrafted)
        {
            if (drafted)
                return "you are already drafted";
            if (!canBeDrafted)
                return "you cannot be drafted";
            return null;
        }

        public static string? UndraftRefusal(bool drafted)
        {
            return drafted ? null : "you are not drafted";
        }

        public static AttackStyle StyleFor(HeldWeapon? weapon)
        {
            return weapon != null && weapon.IsRanged && weapon.HasAmmo ? AttackStyle.Ranged : AttackStyle.Melee;
        }

        public static string Attacking(HeldWeapon? weapon, string label, int x, int z)
        {
            string target = "the " + label + " at (" + x + "," + z + ")";
            if (StyleFor(weapon) == AttackStyle.Ranged)
                return "shooting at " + target + " with your " + weapon!.Label;
            if (weapon != null && weapon.IsRanged)
                return "attacking " + target + " in melee: your " + weapon.Label + " has no ammo";
            return "attacking " + target + " in melee";
        }
    }
}
