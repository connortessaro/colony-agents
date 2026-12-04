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
                case GoTo goTo: return GoToCell(pawn, goTo);
                case Haul haul: return HaulThing(pawn, haul);
                case Eat: return EatBestFood(pawn);
                case Rest: return RestNow(pawn);
                case Flee: return FleeThreats(pawn);
                case Hunt hunt: return HuntAnimal(pawn, hunt);
                case KeepGoing: return new JobRefused("keeping going starts no job");
                case Designate: return new JobRefused("marking work starts no job");
                default: return new JobRefused("unknown action " + action);
            }
        }

        public static JobPlan? CannotActNow(Pawn pawn)
        {
            if (pawn.Dead) return new JobRefused("you are dead");
            if (pawn.Map == null) return new JobRefused("you are not on the map");
            if (pawn.Downed) return new JobRefused("you are down and cannot act");
            if (pawn.Drafted) return new JobRefused("you are drafted: the overseer gives your orders");
            if (pawn.InMentalState) return new JobRefused("you are in a mental break");
            return null;
        }

        private static JobPlan GoToCell(Pawn pawn, GoTo goTo)
        {
            var cell = new IntVec3(goTo.CellX, 0, goTo.CellZ);
            string where = "(" + goTo.CellX + "," + goTo.CellZ + ")";
            if (!cell.InBounds(pawn.Map))
                return new JobRefused(where + " is outside the map");
            if (!pawn.CanReach(cell, PathEndMode.OnCell, Danger.Deadly))
                return new JobRefused("you cannot reach " + where);
            return new JobReady(JobMaker.MakeJob(JobDefOf.Goto, cell), "walking to " + where);
        }

        private static JobPlan HaulThing(Pawn pawn, Haul haul)
        {
            var cell = new IntVec3(haul.CellX, 0, haul.CellZ);
            string where = "(" + haul.CellX + "," + haul.CellZ + ")";
            if (!cell.InBounds(pawn.Map))
                return new JobRefused(where + " is outside the map");
            Thing? thing = pawn.Map.thingGrid.ThingsListAt(cell)
                .FirstOrDefault(candidate => candidate.def.category == ThingCategory.Item && LabelMatches(candidate, haul.Label));
            if (thing == null)
                return new JobRefused("no item named " + haul.Label + " at " + where);
            if (!thing.def.EverHaulable)
                return new JobRefused(haul.Label + " cannot be hauled");
            if (thing.IsForbidden(pawn))
                return new JobRefused(haul.Label + " is forbidden");
            if (!HaulAIUtility.PawnCanAutomaticallyHaulFast_NewTemp(pawn, thing, true))
                return new JobRefused("you cannot reach or reserve " + haul.Label + ", or your hands cannot carry");
            Job? job = HaulAIUtility.HaulToStorageJob(pawn, thing, true);
            if (job == null)
                return new JobRefused("nowhere to haul " + haul.Label + ": no stockpile has room for it, or it is already stored where it belongs");
            return new JobReady(job, "hauling " + haul.Label + " from " + where);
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
                return new JobRefused("there is no food you can reach");
            return new JobReady(job, Describe(job, pawn));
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

        private static JobPlan HuntAnimal(Pawn pawn, Hunt hunt)
        {
            if (pawn.WorkTagIsDisabled(WorkTags.Violent) || pawn.WorkTypeIsDisabled(WorkTypeDefOf.Hunting))
                return new JobRefused("you cannot hunt");
            ThingWithComps? weapon = pawn.equipment?.Primary;
            if (weapon == null || !weapon.def.IsRangedWeapon)
                return new JobRefused("hunting needs a ranged weapon. You hold " + (weapon != null ? weapon.LabelNoCount : "nothing"));
            Pawn? animal = pawn.Map.mapPawns.AllPawnsSpawned
                .Where(other => other.RaceProps.Animal && other.Faction == null && !other.Dead && LabelMatches(other, hunt.Label) && CanSee(pawn, other) && pawn.CanReserve(other))
                .OrderBy(other => other.Position.DistanceTo(pawn.Position))
                .FirstOrDefault();
            if (animal == null)
                return new JobRefused("no wild " + hunt.Label + " is in sight");
            if (!pawn.CanReach(animal, PathEndMode.Touch, Danger.Deadly))
                return new JobRefused("you cannot reach the " + hunt.Label);
            Job job = JobMaker.MakeJob(JobDefOf.Hunt, animal);
            job.ignoreDesignations = true;
            return new JobReady(job, "hunting " + hunt.Label + " at (" + animal.Position.x + "," + animal.Position.z + ")");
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

        private static bool LabelMatches(Thing thing, string label)
        {
            return string.Equals(thing.LabelNoCount, label, StringComparison.OrdinalIgnoreCase)
                || string.Equals(thing.def.label, label, StringComparison.OrdinalIgnoreCase);
        }

        private static int Percent(float level)
        {
            return (int)Math.Round(level * 100f, MidpointRounding.AwayFromZero);
        }
    }
}
