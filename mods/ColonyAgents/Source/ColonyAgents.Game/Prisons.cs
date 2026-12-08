using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class Prisons
    {
        public static PrisonFacts Read(Map map, IntVec3 center)
        {
            List<CaptureCandidate> downedHostiles = Candidates(map, center).Select(Candidate).Where(PrisonRules.ShownForCapture).ToList();
            return new PrisonFacts(map.mapPawns.PrisonersOfColonySpawned.Select(Overseen).ToList(), downedHostiles, PrisonBeds(map));
        }

        public static ActionResult Capture(Map map, List<Pawn> colonists, CapturePawn order)
        {
            List<Pawn> pawns = Candidates(map, OverseerFactsReader.Center(colonists));
            List<CaptureCandidate> candidates = pawns.Select(Candidate).ToList();
            if (!PrisonRules.TryPickTarget(order.Target, candidates, out int targetIndex, out string noTarget))
                return new Refused(noTarget);
            Pawn target = pawns[targetIndex];
            CaptureCandidate candidate = candidates[targetIndex];
            string? whyNot = PrisonRules.WhyNotCapture(candidate, order.AngerFaction);
            if (whyNot != null)
                return new Refused(whyNot);

            List<CaptorFacts> captors = colonists.Select(colonist => Captor(colonist, target)).ToList();
            if (!PrisonRules.TryPickCaptor(order.Colonist, captors, candidate.Name, out int captorIndex, out string noCaptor))
                return new Refused(noCaptor);
            Pawn captor = colonists[captorIndex];

            Building_Bed? bed = RestUtility.FindBedFor(target, captor, checkSocialProperness: false, ignoreOtherReservations: false, GuestStatus.Prisoner)
                ?? RestUtility.FindBedFor(target, captor, checkSocialProperness: false, ignoreOtherReservations: true, GuestStatus.Prisoner);
            if (bed == null)
                return new Refused(PrisonRules.NoPrisonerBed(candidate.Name));

            Job job = JobMaker.MakeJob(JobDefOf.Capture, target, bed);
            job.count = 1;
            if (!captor.jobs.TryTakeOrderedJob(job, JobTag.Misc))
                return new Refused(captor.Name.ToStringShort + " could not start the capture job");
            return PrisonRules.CaptureStarted(captor.Name.ToStringShort, candidate, bed.Position.x, bed.Position.z);
        }

        public static ActionResult MarkPrisonBed(Map map, MarkPrisonBed order)
        {
            var cell = new IntVec3(order.CellX, 0, order.CellZ);
            string where = PrisonRules.Cell(order.CellX, order.CellZ);
            if (!cell.InBounds(map))
                return new Refused(where + " is outside the map");
            Building_Bed? bed = cell.GetThingList(map).OfType<Building_Bed>().FirstOrDefault(each => each.Faction == Faction.OfPlayer);
            if (bed == null)
                return new Refused("there is no built colony bed at " + where + ". " + MedicalText.BedsLine(MedicalCare.Beds(map)));
            string theBed = "the " + bed.LabelNoCount + " at " + where;
            if (!bed.def.building.bed_humanlike || bed.ForHumanBabies)
                return new Refused(theBed + " is not a bed for grown people, so it cannot hold a prisoner");
            if (bed.ForPrisoners == order.ForPrisoners)
                return new Done(theBed + " is already for " + (order.ForPrisoners ? "prisoners" : "colonists"));
            List<string> formerOwners = bed.OwnersForReading.Select(owner => owner.LabelShort).ToList();
            bed.ForOwnerType = order.ForPrisoners ? BedOwnerType.Prisoner : BedOwnerType.Colonist;
            Room? room = bed.GetRoom();
            return PrisonRules.BedMarked(theBed, order.ForPrisoners, formerOwners, closedRoom: room != null && room.IsPrisonCell);
        }

        public static ActionResult SetInteraction(Map map, List<Pawn> colonists, SetPrisonerInteraction order)
        {
            List<Pawn> prisoners = map.mapPawns.PrisonersOfColonySpawned.ToList();
            List<OverseenPrisoner> overseen = prisoners.Select(Overseen).ToList();
            if (!PrisonRules.TryPickPrisoner(order.Prisoner, overseen, out int index, out string refusal))
                return new Refused(refusal);
            bool anyWarden = colonists.Any(colonist => PrisonRules.IsWarden(WorkSettings.Priorities(colonist)));
            ActionResult result = PrisonRules.SetInteraction(overseen[index], order.Interaction, anyWarden);
            if (result is Done)
                prisoners[index].guest.SetExclusiveInteraction(Mode(order.Interaction));
            return result;
        }

        private static List<Pawn> Candidates(Map map, IntVec3 center)
        {
            return map.mapPawns.AllPawnsSpawned
                .Where(pawn => pawn.RaceProps.Humanlike && !pawn.IsColonist && !pawn.Position.Fogged(map))
                .OrderBy(pawn => pawn.Position.DistanceToSquared(center))
                .ToList();
        }

        private static CaptureCandidate Candidate(Pawn pawn)
        {
            Faction? faction = pawn.Faction;
            return new CaptureCandidate(pawn.LabelShort, pawn.KindLabel, faction?.Name ?? "no faction", pawn.Position.x, pawn.Position.z)
            {
                Hostile = pawn.HostileTo(Faction.OfPlayer),
                Downed = pawn.Downed,
                CanBeCaptured = pawn.CanBeCaptured(),
                IsPrisoner = pawn.IsPrisonerOfColony,
                AngersFaction = faction != null && faction != Faction.OfPlayer && !faction.Hidden && !faction.HostileTo(Faction.OfPlayer) && !pawn.IsPrisonerOfColony,
                Recruitable = pawn.guest == null || pawn.guest.Recruitable,
                HoursUntilBleedingOut = BodyReader.HoursUntilBleedingOut(pawn),
                Skills = BodyReader.Skills(pawn),
            };
        }

        private static CaptorFacts Captor(Pawn colonist, Pawn target)
        {
            return new CaptorFacts(colonist.Name.ToStringShort, (int)colonist.Position.DistanceTo(target.Position))
            {
                WhyNotAble = WhyNotAble(colonist),
                CanReach = HealthAIUtility.CanRescueNow(colonist, target, forced: true),
            };
        }

        private static string WhyNotAble(Pawn colonist)
        {
            if (colonist.Downed)
                return "is downed";
            if (colonist.InMentalState)
                return "is in a mental break";
            if (!colonist.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
                return "cannot carry anyone";
            return "";
        }

        private static OverseenPrisoner Overseen(Pawn prisoner)
        {
            float resistance = prisoner.guest.Resistance;
            return new OverseenPrisoner(prisoner.LabelShort, prisoner.KindLabel, prisoner.Faction?.Name ?? "no faction", InteractionWord(prisoner.guest.ExclusiveInteractionMode))
            {
                Resistance = resistance >= 0 ? resistance : null,
                Recruitable = prisoner.guest.Recruitable,
                InPrisonRoom = prisoner.GetRoom()?.IsPrisonCell == true,
                Escaping = PrisonBreakUtility.IsPrisonBreaking(prisoner),
                Downed = prisoner.Downed,
                Bed = BodyReader.Bed(prisoner),
                Conditions = BodyReader.CareConditions(prisoner),
                HoursUntilBleedingOut = BodyReader.HoursUntilBleedingOut(prisoner),
                Skills = BodyReader.Skills(prisoner),
            };
        }

        private static PrisonerInteractionModeDef Mode(PrisonerInteraction interaction)
        {
            return interaction switch
            {
                PrisonerInteraction.ReduceResistance => PrisonerInteractionModeDefOf.ReduceResistance,
                PrisonerInteraction.Recruit => PrisonerInteractionModeDefOf.AttemptRecruit,
                PrisonerInteraction.Release => PrisonerInteractionModeDefOf.Release,
                _ => PrisonerInteractionModeDefOf.MaintainOnly,
            };
        }

        private static string InteractionWord(PrisonerInteractionModeDef? mode)
        {
            foreach (PrisonerInteraction interaction in Enum.GetValues(typeof(PrisonerInteraction)))
                if (Mode(interaction) == mode)
                    return PrisonRules.Word(interaction);
            return mode?.label ?? "none";
        }

        private static List<PrisonBedReading> PrisonBeds(Map map)
        {
            return map.listerBuildings.AllBuildingsColonistOfClass<Building_Bed>()
                .Where(bed => bed.ForPrisoners)
                .Select(bed => new PrisonBedReading(bed.Position.x, bed.Position.z, string.Join(" and ", bed.OwnersForReading.Select(owner => owner.LabelShort))))
                .ToList();
        }
    }
}
