using System;

namespace ColonyAgents.Core
{
    public abstract record AmmoPlan;

    public sealed record NoAmmoNeeded : AmmoPlan;

    public sealed record AmmoCarried : AmmoPlan;

    public sealed record AmmoToFetch(string Label, int Count, int CellX, int CellZ) : AmmoPlan;

    public sealed record NoAmmoToFetch : AmmoPlan;

    public static class ArmRules
    {
        public const int MagazinesToCarry = 4;
        public const int RoundsWithoutMagazine = 20;

        public static string? ColonistRefusal(string colonist, bool downed, bool inMentalBreak, bool incapableOfViolence)
        {
            if (downed)
                return colonist + " is down and cannot take up a weapon";
            if (inMentalBreak)
                return colonist + " is in a mental break and takes no orders";
            if (incapableOfViolence)
                return colonist + " is incapable of violence, so " + colonist + " cannot take up a weapon";
            return null;
        }

        public static string NoneFound(string label)
        {
            return "there is no weapon named " + label + " lying on the home map where the colony has seen it";
        }

        public static string? WeaponRefusal(string colonist, GearFacts weapon)
        {
            string item = Item(weapon);
            if (weapon.IncapableOfShooting)
                return colonist + " is incapable of shooting, so " + colonist + " cannot take up " + item + ", a ranged weapon";
            if (weapon.CannotManipulate)
                return colonist + "'s hands cannot hold anything";
            if (!weapon.Reachable)
                return colonist + " cannot reach " + item;
            if (weapon.ClaimedByOther)
                return "someone else has already claimed " + item;
            if (weapon.Burning)
                return item + " is burning";
            if (weapon.GameRefusal.Length > 0)
                return "the game does not let " + colonist + " use " + item + ": " + weapon.GameRefusal.TrimEnd('.');
            return null;
        }

        public static string Started(string colonist, GearFacts weapon, AmmoPlan ammo)
        {
            string started = colonist + " is going to equip " + Item(weapon);
            switch (ammo)
            {
                case AmmoCarried:
                    return started + " and already carries ammo for it";
                case AmmoToFetch fetch:
                    return started + ", then pick up " + Ammo(fetch) + " for it";
                case NoAmmoToFetch:
                    return started + "; no ammo for it lies on the home map within reach, so it cannot shoot yet";
                default:
                    return started;
            }
        }

        public static string AlreadyHolds(string colonist, string weaponLabel, AmmoPlan ammo)
        {
            string holds = colonist + " already holds the " + weaponLabel;
            switch (ammo)
            {
                case AmmoCarried:
                    return holds + " and carries ammo for it";
                case NoAmmoToFetch:
                    return holds + "; no ammo for it lies on the home map within reach";
                default:
                    return holds;
            }
        }

        public static string FetchingAmmo(string colonist, string weaponLabel, AmmoToFetch ammo)
        {
            return colonist + " already holds the " + weaponLabel + " and is going to pick up " + Ammo(ammo) + " for it";
        }

        public static int RoundsToTake(int magazineSize, int roundsInStack, int roundsThatFit)
        {
            int wanted = magazineSize > 0 ? magazineSize * MagazinesToCarry : RoundsWithoutMagazine;
            return Math.Max(0, Math.Min(wanted, Math.Min(roundsInStack, roundsThatFit)));
        }

        private static string Item(GearFacts weapon)
        {
            return "the " + weapon.Label + " at (" + weapon.CellX + "," + weapon.CellZ + ")";
        }

        private static string Ammo(AmmoToFetch ammo)
        {
            return ammo.Count + " " + ammo.Label + " at (" + ammo.CellX + "," + ammo.CellZ + ")";
        }
    }
}
