using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class Ammo
    {
        public sealed record GunAmmo(IReadOnlyList<ThingDef> Kinds, int MagazineSize);

        public static bool HasAmmoOrMagazine(ThingWithComps weapon)
        {
            ThingComp? ammoUser = AmmoUser(weapon);
            if (ammoUser == null)
                return true;
            object? answer = ammoUser.GetType().GetProperty("HasAndUsesAmmoOrMagazine")?.GetValue(ammoUser);
            return answer is not bool hasAmmo || hasAmmo;
        }

        public static GunAmmo? Needed(Thing weapon)
        {
            if (weapon is not ThingWithComps withComps)
                return null;
            ThingComp? ammoUser = AmmoUser(withComps);
            if (ammoUser == null)
                return null;
            Type type = ammoUser.GetType();
            if (type.GetProperty("UseAmmo")?.GetValue(ammoUser) is not true)
                return null;
            object? ammoSet = type.GetProperty("CurAmmoSet")?.GetValue(ammoUser);
            if (ammoSet?.GetType().GetField("ammoTypes")?.GetValue(ammoSet) is not IEnumerable links)
                return null;
            var kinds = new List<ThingDef>();
            foreach (object? link in links)
                if (link?.GetType().GetField("ammo")?.GetValue(link) is ThingDef kind)
                    kinds.Add(kind);
            if (kinds.Count == 0)
                return null;
            int magazineSize = type.GetProperty("MagSize")?.GetValue(ammoUser) is int size ? size : 0;
            return new GunAmmo(kinds, magazineSize);
        }

        public static int? RoundsLeft(Pawn pawn)
        {
            ThingWithComps? weapon = pawn.equipment?.Primary;
            if (weapon == null)
                return null;
            GunAmmo? ammo = Needed(weapon);
            if (ammo == null)
                return null;
            int carried = pawn.inventory?.innerContainer.Where(thing => ammo.Kinds.Contains(thing.def)).Sum(thing => thing.stackCount) ?? 0;
            return RoundsInMagazine(weapon) + carried;
        }

        public static bool MagazineEmpty(ThingWithComps gun)
        {
            GunAmmo? ammo = Needed(gun);
            return ammo != null && ammo.MagazineSize > 0 && RoundsInMagazine(gun) == 0;
        }

        private static int RoundsInMagazine(ThingWithComps weapon)
        {
            ThingComp? ammoUser = AmmoUser(weapon);
            return ammoUser?.GetType().GetProperty("CurMagCount")?.GetValue(ammoUser) is int rounds ? rounds : 0;
        }

        public static int RoundsOnMap(Map map, GunAmmo ammo)
        {
            return StacksOnMap(map, ammo).Sum(stack => stack.stackCount);
        }

        public static AmmoPlan Plan(Pawn pawn, Thing weapon, IntVec3 searchFrom, out Thing? stackToTake)
        {
            stackToTake = null;
            GunAmmo? ammo = Needed(weapon);
            if (ammo == null)
                return new NoAmmoNeeded();
            if (pawn.inventory != null && pawn.inventory.innerContainer.Any(carried => ammo.Kinds.Contains(carried.def)))
                return new AmmoCarried();
            IEnumerable<Thing> stacks = StacksOnMap(pawn.Map, ammo)
                .Where(stack => pawn.CanReach(stack, PathEndMode.ClosestTouch, Danger.Deadly) && pawn.CanReserve(stack))
                .OrderBy(stack => stack.Position.DistanceToSquared(searchFrom));
            foreach (Thing stack in stacks)
            {
                int rounds = ArmRules.RoundsToTake(ammo.MagazineSize, stack.stackCount, RoundsThatFit(pawn, stack));
                if (rounds <= 0)
                    continue;
                stackToTake = stack;
                return new AmmoToFetch(stack.LabelNoCount, rounds, stack.Position.x, stack.Position.z);
            }
            return new NoAmmoToFetch();
        }

        public static Job TakeJob(Thing stack, int rounds)
        {
            Job job = JobMaker.MakeJob(JobDefOf.TakeInventory, stack);
            job.count = rounds;
            job.playerForced = true;
            return job;
        }

        private static IEnumerable<Thing> StacksOnMap(Map map, GunAmmo ammo)
        {
            return ammo.Kinds
                .SelectMany(kind => map.listerThings.ThingsOfDef(kind))
                .Where(stack => stack.Spawned && !stack.Position.Fogged(map));
        }

        private static int RoundsThatFit(Pawn pawn, Thing stack)
        {
            ThingComp? inventory = pawn.AllComps.FirstOrDefault(comp => comp.GetType().Name == "CompInventory");
            MethodInfo? canFit = inventory?.GetType().GetMethod("CanFitInInventory", new[] { typeof(Thing), typeof(int).MakeByRefType(), typeof(bool), typeof(bool) });
            if (canFit == null)
                return stack.stackCount;
            object?[] arguments = { stack, 0, false, false };
            canFit.Invoke(inventory, arguments);
            return arguments[1] is int count ? count : 0;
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
