using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record OverseenHostile(string Label, string Weapon, int X, int Z)
    {
        public string Group { get; init; } = "";
    }

    public static class HostileText
    {
        public const int MostGroupsListed = 6;
        public const int MostWeaponsPerGroup = 5;

        public static string Section(IReadOnlyList<OverseenHostile> hostiles, IReadOnlyList<OverseenColonist> colonists, IReadOnlyList<string> defenders, int centerX, int centerZ)
        {
            var text = new StringBuilder();
            if (hostiles.Count == 0)
                return "Hostiles on the map: none";
            List<IGrouping<string, OverseenHostile>> groups = hostiles
                .GroupBy(hostile => hostile.Group.Length > 0 ? hostile.Group : hostile.Label)
                .OrderBy(group => group.Min(hostile => CellsAway(hostile.X, hostile.Z, centerX, centerZ)))
                .ToList();
            text.Append("Hostiles on the map: ").Append(hostiles.Count).Append(groups.Count == 1 ? " in 1 group" : " in " + groups.Count + " groups").Append(", nearest group first\n");
            foreach (IGrouping<string, OverseenHostile> group in groups.Take(MostGroupsListed))
                AppendGroup(text, group, centerX, centerZ);
            if (groups.Count > MostGroupsListed)
                text.Append("  and ").Append(groups.Count - MostGroupsListed).Append(" more groups\n");
            text.Append("Colonists in the fight:\n");
            foreach (OverseenColonist colonist in colonists)
                AppendFighter(text, colonist, hostiles);
            if (defenders.Count > 0)
                text.Append("Drafted by my orders: ").Append(string.Join(", ", defenders)).Append('\n');
            return text.ToString().TrimEnd('\n');
        }

        private static void AppendGroup(StringBuilder text, IGrouping<string, OverseenHostile> group, int centerX, int centerZ)
        {
            OverseenHostile nearest = group.OrderBy(hostile => CellsAway(hostile.X, hostile.Z, centerX, centerZ)).First();
            text.Append("  ").Append(group.Key).Append(": ").Append(group.Count())
                .Append(", nearest at (").Append(nearest.X).Append(',').Append(nearest.Z).Append("), ")
                .Append(CellsAway(nearest.X, nearest.Z, centerX, centerZ)).Append(" cells from the colony center");
            List<string> weapons = group.Where(hostile => hostile.Weapon.Length > 0)
                .GroupBy(hostile => hostile.Weapon)
                .OrderByDescending(weapon => weapon.Count())
                .Select(weapon => weapon.Count() > 1 ? weapon.Key + " x" + weapon.Count() : weapon.Key)
                .ToList();
            if (weapons.Count > 0)
                text.Append("; weapons: ").Append(string.Join(", ", weapons.Take(MostWeaponsPerGroup)));
            if (weapons.Count > MostWeaponsPerGroup)
                text.Append(" and ").Append(weapons.Count - MostWeaponsPerGroup).Append(" more");
            text.Append('\n');
        }

        private static void AppendFighter(StringBuilder text, OverseenColonist colonist, IReadOnlyList<OverseenHostile> hostiles)
        {
            int nearestHostile = hostiles.Min(hostile => CellsAway(hostile.X, hostile.Z, colonist.X, colonist.Z));
            text.Append("  ").Append(colonist.Name).Append(" at (").Append(colonist.X).Append(',').Append(colonist.Z).Append(')');
            if (colonist.Drafted)
                text.Append(", drafted");
            text.Append(", ").Append(nearestHostile).Append(" cells from the nearest hostile: ").Append(WeaponText(colonist));
            text.Append("; health ").Append(colonist.HealthPercent).Append('%');
            if (colonist.Downed)
                text.Append(", downed");
            if (colonist.HoursUntilBleedingOut is int hours)
                text.Append(", bleeds to death in about ").Append(hours).Append(hours == 1 ? " hour" : " hours").Append(" unless tended");
            text.Append('\n');
        }

        private static string WeaponText(OverseenColonist colonist)
        {
            if (!colonist.CanDoViolence)
                return "cannot fight";
            HeldWeapon? weapon = colonist.Weapon;
            if (weapon == null)
                return "no weapon, fists only";
            if (!weapon.IsRanged)
                return weapon.Label + ", melee";
            if (colonist.RoundsLeft is int rounds)
                return rounds > 0 ? weapon.Label + ", ranged, " + rounds + " rounds left" : weapon.Label + ", ranged, no ammo so it will not shoot";
            return weapon.Label + (weapon.HasAmmo ? ", ranged" : ", ranged, no ammo so it will not shoot");
        }

        public static int CellsAway(int x, int z, int fromX, int fromZ)
        {
            int dx = x - fromX;
            int dz = z - fromZ;
            return (int)Math.Round(Math.Sqrt(dx * dx + dz * dz), MidpointRounding.AwayFromZero);
        }
    }
}
