using System;
using System.Linq;
using Verse;

namespace ColonyAgents.Game
{
    public static class Ammo
    {
        public static bool HasAmmoOrMagazine(ThingWithComps weapon)
        {
            ThingComp? ammoUser = AmmoUser(weapon);
            if (ammoUser == null)
                return true;
            object? answer = ammoUser.GetType().GetProperty("HasAndUsesAmmoOrMagazine")?.GetValue(ammoUser);
            return answer is not bool hasAmmo || hasAmmo;
        }

        private static ThingComp? AmmoUser(ThingWithComps weapon)
        {
            return weapon.AllComps.FirstOrDefault(comp => IsAmmoUser(comp.GetType()));
        }

        private static bool IsAmmoUser(Type? type)
        {
            for (; type != null; type = type.BaseType)
                if (type.Name == "CompAmmoUser")
                    return true;
            return false;
        }
    }
}
