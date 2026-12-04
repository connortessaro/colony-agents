using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class Arming
    {
        public static ActionResult Arm(List<Pawn> colonists, ArmColonist order)
        {
            Pawn? colonist = colonists.FirstOrDefault(each => NameMatching.Same(order.Colonist, each.Name.ToStringShort));
            if (colonist == null)
                return new Refused("there is no colonist named " + order.Colonist + ". Colonists: " + string.Join(", ", colonists.Select(each => each.Name.ToStringShort)));
            string name = colonist.Name.ToStringShort;
            string? cannot = ArmRules.ColonistRefusal(name, colonist.Downed, colonist.InMentalState, colonist.WorkTagIsDisabled(WorkTags.Violent));
            if (cannot != null)
                return new Refused(cannot);
            ThingWithComps? held = colonist.equipment?.Primary;
            if (held != null && Hands.LabelMatches(held, order.Weapon))
                return FetchAmmoForHeldGun(colonist, name, held);
            List<Thing> named = Hands.NearestNamed(colonist, order.Weapon, Hands.WeaponsOnMap(colonist.Map));
            if (named.Count == 0)
                return new Refused(ArmRules.NoneFound(order.Weapon));
            string? closestRefusal = null;
            foreach (Thing weapon in named)
            {
                GearFacts facts = Hands.ReadGear(colonist, GearKind.Weapon, weapon);
                string? refusal = ArmRules.WeaponRefusal(name, facts);
                if (refusal == null)
                    return Equip(colonist, name, weapon, facts);
                closestRefusal ??= refusal;
            }
            return new Refused(closestRefusal!);
        }

        private static ActionResult Equip(Pawn colonist, string name, Thing weapon, GearFacts facts)
        {
            AmmoPlan ammo = Ammo.Plan(colonist, weapon, weapon.Position, out Thing? stack);
            if (!colonist.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Equip, weapon), JobTag.Misc))
                return GameDidNotStartIt(colonist);
            if (ammo is AmmoToFetch fetch)
                colonist.jobs.jobQueue.EnqueueLast(Ammo.TakeJob(stack!, fetch.Count), JobTag.Misc);
            return new Done(ArmRules.Started(name, facts, ammo));
        }

        private static ActionResult FetchAmmoForHeldGun(Pawn colonist, string name, ThingWithComps held)
        {
            AmmoPlan ammo = Ammo.Plan(colonist, held, colonist.Position, out Thing? stack);
            if (ammo is not AmmoToFetch fetch)
                return new Refused(ArmRules.AlreadyHolds(name, held.LabelNoCount, ammo));
            if (!colonist.jobs.TryTakeOrderedJob(Ammo.TakeJob(stack!, fetch.Count), JobTag.Misc))
                return GameDidNotStartIt(colonist);
            return new Done(ArmRules.FetchingAmmo(name, held.LabelNoCount, fetch));
        }

        private static ActionResult GameDidNotStartIt(Pawn colonist)
        {
            string busy = colonist.jobs.curDriver != null ? colonist.jobs.curDriver.GetReport() : "doing nothing";
            return new Refused("the game did not start it: " + colonist.Name.ToStringShort + " is " + busy);
        }

        public static IReadOnlyList<LooseWeapon> LooseWeapons(Map map, IntVec3 center)
        {
            return Hands.WeaponsOnMap(map)
                .OrderBy(weapon => weapon.Position.DistanceToSquared(center))
                .Select(weapon => ReadLooseWeapon(map, weapon))
                .ToList();
        }

        private static LooseWeapon ReadLooseWeapon(Map map, Thing weapon)
        {
            Ammo.GunAmmo? ammo = Ammo.Needed(weapon);
            return new LooseWeapon(weapon.LabelNoCount, weapon.Position.x, weapon.Position.z, weapon.def.IsRangedWeapon)
            {
                NeedsAmmo = ammo != null,
                AmmoOnMap = ammo == null ? 0 : Ammo.RoundsOnMap(map, ammo),
            };
        }
    }
}
