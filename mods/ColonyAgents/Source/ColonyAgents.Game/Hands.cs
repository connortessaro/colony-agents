using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class Hands
    {
        private const float NotHungryAbovePercent = 0.9f;
        private const float NotTiredAbovePercent = 0.9f;

        public static JobPlan Plan(Pawn pawn, ColonistAction action)
        {
            JobPlan? refusal = CannotActNow(pawn);
            if (refusal != null)
                return refusal;
            switch (action)
            {
                case Eat: return EatBestFood(pawn);
                case Rest: return RestNow(pawn);
                case Flee: return FleeThreats(pawn);
                case TakeShelter: return GoToShelter(pawn);
                case Attack attack: return AttackCreature(pawn, attack);
                case Equip equip: return EquipWeapon(pawn, equip);
                case Wear wear: return WearApparel(pawn, wear);
                case Rescue rescue: return Caring.Rescue(pawn, rescue);
                case Tend tend: return Caring.Tend(pawn, tend);
                case TakeCoverAt takeCover: return Positions.TakeCover(pawn, takeCover);
                case RetreatTo retreat: return Positions.Retreat(pawn, retreat);
                case FightFire fightFire: return Firefighting.Fight(pawn, fightFire);
                default: return new JobRefused("unknown action " + action);
            }
        }

        public static JobPlan? CannotActNow(Pawn pawn)
        {
            if (pawn.Dead) return new JobRefused("you are dead");
            if (pawn.Map == null) return new JobRefused("you are not on the map");
            if (pawn.Downed) return new JobRefused("you are down and cannot act");
            if (pawn.InMentalState) return new JobRefused("you are in a mental break");
            return null;
        }

        private static JobPlan EatBestFood(Pawn pawn)
        {
            Need_Food? food = pawn.needs?.food;
            if (food == null)
                return new JobRefused("you do not need food");
            if (food.CurLevelPercentage > NotHungryAbovePercent)
                return new JobRefused("you are not hungry: Food " + Percent(food.CurLevelPercentage) + "%");
            Job? job = new HungerJobGiver().Give(pawn);
            if (job == null)
                return new JobRefused(WhyThereIsNoFoodToEat(pawn, food));
            return new JobReady(job, Describe(job, pawn));
        }

        private static string WhyThereIsNoFoodToEat(Pawn pawn, Need_Food need)
        {
            List<FoodWithinReach> food = pawn.Map.listerThings.ThingsInGroup(ThingRequestGroup.FoodSourceNotPlantOrTree)
                .Where(thing => thing != pawn && pawn.WillEat(thing) && pawn.CanReach(thing, PathEndMode.ClosestTouch, Danger.Deadly))
                .OrderBy(thing => thing.Position.DistanceToSquared(pawn.Position))
                .Select(thing => ReadFood(pawn, thing))
                .ToList();
            return EatRules.Refusal(new EatFacts(food, Percent(need.CurLevelPercentage), Percent(need.PercentageThreshUrgentlyHungry)));
        }

        private static FoodWithinReach ReadFood(Pawn pawn, Thing thing)
        {
            return new FoodWithinReach(NameMatching.WithoutCellAndStackCount(thing.Label), thing is Corpse, IsRawFood(thing));
        }

        private static bool IsRawFood(Thing thing)
        {
            return thing.def.ingestible != null && thing.def.ingestible.preferability < FoodPreferability.MealAwful;
        }

        private static JobPlan RestNow(Pawn pawn)
        {
            Need_Rest? rest = pawn.needs?.rest;
            if (rest == null)
                return new JobRefused("you do not need rest");
            if (rest.CurLevelPercentage > NotTiredAbovePercent)
                return new JobRefused("you are not tired: Sleep " + Percent(rest.CurLevelPercentage) + "%");
            Building_Bed? bed = RestUtility.FindBedFor(pawn);
            if (bed != null)
                return new JobReady(JobMaker.MakeJob(JobDefOf.LayDown, bed), "going to bed");
            return new JobReady(JobMaker.MakeJob(JobDefOf.LayDown, pawn.Position), "lying down on the ground, no bed is free");
        }

        private static JobPlan FleeThreats(Pawn pawn)
        {
            List<Thing> threats = pawn.Map.mapPawns.AllPawnsSpawned
                .Where(other => other.HostileTo(pawn) && !other.Downed && CanSee(pawn, other))
                .Cast<Thing>()
                .ToList();
            if (threats.Count == 0)
                return new JobRefused("nothing hostile is in sight, so there is nothing to flee from");
            IntVec3 destination = CellFinderLoose.GetFleeDest(pawn, threats);
            Job job = JobMaker.MakeJob(JobDefOf.Flee, destination, threats[0]);
            return new JobReady(job, "fleeing to (" + destination.x + "," + destination.z + ") from " + threats.Count + " hostile(s)");
        }

        private static JobPlan AttackCreature(Pawn pawn, Attack attack)
        {
            if (pawn.WorkTagIsDisabled(WorkTags.Violent))
                return new JobRefused("you are incapable of violence");
            Pawn? target = pawn.Map.mapPawns.AllPawnsSpawned
                .Where(other => !other.Dead && IsHostileOrWild(other) && LabelMatches(other, attack.Label) && CanSee(pawn, other))
                .OrderBy(other => other.Downed)
                .ThenBy(other => other.Position.DistanceToSquared(pawn.Position))
                .FirstOrDefault();
            if (target == null)
                return new JobRefused("no hostile or wild " + attack.Label + " is in sight");
            HeldWeapon? weapon = Weapon(pawn);
            string description = FightRules.Attacking(weapon, attack.Label, target.Position.x, target.Position.z);
            if (FightRules.StyleFor(weapon) == AttackStyle.Ranged)
            {
                Verb gun = pawn.equipment!.PrimaryEq.PrimaryVerb;
                if (gun.CanHitTarget(target))
                    return new JobReady(JobMaker.MakeJob(JobDefOf.AttackStatic, target), description);
                if (!pawn.Position.InHorDistOf(target.Position, gun.EffectiveRange))
                    return new JobRefused("the " + attack.Label + " is " + (int)pawn.Position.DistanceTo(target.Position) + " cells away, beyond the " + (int)gun.EffectiveRange + "-cell range of your " + weapon!.Label);
                return new JobRefused("you have no clear shot at the " + attack.Label + " from here");
            }
            if (!pawn.CanReach(target, PathEndMode.Touch, Danger.Deadly))
                return new JobRefused("you cannot reach the " + attack.Label);
            if (pawn.meleeVerbs.TryGetMeleeVerb(target) == null)
                return new JobRefused("you have no way to fight in melee");
            Job job = JobMaker.MakeJob(JobDefOf.AttackMelee, target);
            job.killIncappedTarget = target.Downed;
            return new JobReady(job, description);
        }

        private static bool IsHostileOrWild(Pawn other)
        {
            return other.HostileTo(Faction.OfPlayer) || (other.Faction == null && other.NonHumanlikeOrWildMan());
        }

        internal static HeldWeapon? Weapon(Pawn pawn)
        {
            ThingWithComps? weapon = pawn.equipment?.Primary;
            if (weapon == null)
                return null;
            bool isRanged = FloatMenuUtility.UseRangedAttack(pawn);
            return new HeldWeapon(weapon.LabelNoCount, isRanged, isRanged && Ammo.HasAmmoOrMagazine(weapon));
        }

        internal static IEnumerable<Thing> WeaponsOnMap(Map map)
        {
            return map.listerThings.ThingsInGroup(ThingRequestGroup.Weapon)
                .Where(thing => thing.HasComp<CompEquippable>() && thing.Spawned && !thing.Position.Fogged(map));
        }

        private static JobPlan EquipWeapon(Pawn pawn, Equip equip)
        {
            if (pawn.equipment == null)
                return new JobRefused("you cannot hold a weapon");
            ThingWithComps? held = pawn.equipment.Primary;
            if (held != null && LabelMatches(held, equip.Label))
                return new JobRefused(GearRules.AlreadyHave(GearKind.Weapon, held.LabelNoCount));
            return TakeGear(pawn, GearKind.Weapon, equip.Label, WeaponsOnMap(pawn.Map), JobDefOf.Equip);
        }

        private static JobPlan WearApparel(Pawn pawn, Wear wear)
        {
            if (pawn.apparel == null)
                return new JobRefused("you cannot wear clothing");
            Apparel? worn = pawn.apparel.WornApparel.FirstOrDefault(apparel => LabelMatches(apparel, wear.Label));
            if (worn != null)
                return new JobRefused(GearRules.AlreadyHave(GearKind.Apparel, worn.LabelNoCount));
            IEnumerable<Thing> clothing = pawn.Map.listerThings.ThingsInGroup(ThingRequestGroup.Apparel)
                .Where(thing => thing is Apparel);
            return TakeGear(pawn, GearKind.Apparel, wear.Label, clothing, JobDefOf.Wear);
        }

        internal static List<Thing> NearestNamed(Pawn pawn, string label, IEnumerable<Thing> things)
        {
            return things
                .Where(thing => thing.Spawned && !thing.Position.Fogged(pawn.Map) && LabelMatches(thing, label))
                .OrderBy(thing => thing.Position.DistanceToSquared(pawn.Position))
                .ToList();
        }

        private static JobPlan TakeGear(Pawn pawn, GearKind kind, string label, IEnumerable<Thing> things, JobDef jobDef)
        {
            List<Thing> named = NearestNamed(pawn, label, things);
            if (named.Count == 0)
                return new JobRefused(GearRules.NoneFound(kind, label));
            string? closestRefusal = null;
            foreach (Thing thing in named)
            {
                GearFacts facts = ReadGear(pawn, kind, thing);
                string? refusal = GearRules.Refusal(facts);
                if (refusal == null)
                    return new JobReady(JobMaker.MakeJob(jobDef, thing), GearRules.Started(facts));
                closestRefusal ??= refusal;
            }
            return new JobRefused(closestRefusal!);
        }

        internal static GearFacts ReadGear(Pawn pawn, GearKind kind, Thing thing)
        {
            bool isWeapon = kind == GearKind.Weapon;
            bool gameAllows = EquipmentUtility.CanEquip(thing, pawn, out string gameRefusal);
            return new GearFacts(kind, thing.LabelNoCount, thing.Position.x, thing.Position.z)
            {
                IncapableOfViolence = isWeapon && pawn.WorkTagIsDisabled(WorkTags.Violent),
                IncapableOfShooting = isWeapon && thing.def.IsRangedWeapon && pawn.WorkTagIsDisabled(WorkTags.Shooting),
                CannotManipulate = isWeapon && !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation),
                MissingBodyParts = !isWeapon && !ApparelUtility.HasPartsToWear(pawn, thing.def),
                Reachable = pawn.CanReach(thing, PathEndMode.ClosestTouch, Danger.Deadly),
                ClaimedByOther = !pawn.CanReserve(thing),
                Burning = thing.IsBurning(),
                WouldReplaceLockedApparel = thing is Apparel apparel && pawn.apparel.WouldReplaceLockedApparel(apparel),
                GameRefusal = gameAllows ? "" : gameRefusal ?? "",
            };
        }

        private static JobPlan GoToShelter(Pawn pawn)
        {
            Map map = pawn.Map;
            if (IsShelter(map, pawn.Position))
                return new JobRefused("you are already under a roof in a room, out of the open");
            IntVec3 shelter = IntVec3.Invalid;
            RegionTraverser.BreadthFirstTraverse(pawn.Position, map, (from, to) => to.Allows(TraverseParms.For(pawn), false), region =>
            {
                if (region.IsDoorway || region.Room == null || region.Room.PsychologicallyOutdoors)
                    return false;
                foreach (IntVec3 cell in region.Cells.OrderBy(cell => cell.DistanceToSquared(pawn.Position)))
                {
                    if (IsShelter(map, cell) && pawn.CanReach(cell, PathEndMode.OnCell, Danger.Deadly))
                    {
                        shelter = cell;
                        return true;
                    }
                }
                return false;
            });
            if (!shelter.IsValid)
                return new JobRefused("there is no roofed room you can reach");
            return new JobReady(JobMaker.MakeJob(JobDefOf.Goto, shelter), "walking to (" + shelter.x + "," + shelter.z + "), under a roof in a room");
        }

        private static bool IsShelter(Map map, IntVec3 cell)
        {
            Room? room = cell.GetRoom(map);
            return room != null && !room.PsychologicallyOutdoors && cell.Roofed(map) && !cell.Fogged(map)
                && (cell.Standable(map) || cell.GetFirstThing<Building_Bed>(map) != null);
        }

        private static string Describe(Job job, Pawn pawn)
        {
            string report = job.GetReport(pawn).TrimEnd('.');
            return report.Length == 0 ? report : char.ToLowerInvariant(report[0]) + report.Substring(1);
        }

        private static bool CanSee(Pawn viewer, Thing target)
        {
            return target != viewer
                && target.Position.InHorDistOf(viewer.Position, SightReader.SightRadiusInCells)
                && GenSight.LineOfSight(viewer.Position, target.Position, viewer.Map, true);
        }

        internal static bool LabelMatches(Thing thing, string askedLabel)
        {
            return NameMatching.AskedForThing(askedLabel, NamesOf(thing));
        }

        private static IEnumerable<string> NamesOf(Thing thing)
        {
            yield return thing.LabelNoCount.StripTags();
            yield return thing.LabelShort.StripTags();
            yield return thing.def.label;
            string? title = (thing as Pawn)?.story?.TitleShortCap;
            if (!title.NullOrEmpty())
                yield return title!;
        }

        private static int Percent(float level)
        {
            return (int)Math.Round(level * 100f, MidpointRounding.AwayFromZero);
        }
    }
}
