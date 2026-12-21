using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class Caring
    {
        public static JobPlan Rescue(Pawn pawn, Rescue order)
        {
            Pawn? patient = Patient(pawn, order.Patient, out string unknown);
            if (patient == null)
                return new JobRefused(unknown);
            PatientFacts facts = ReadPatient(pawn, patient);
            string? refusal = CareRules.RescueRefusal(facts, ReadCarer(pawn));
            if (refusal != null)
                return new JobRefused(refusal);
            if (facts.Carrier is CarriedByYou)
                return RescueUnderWay(pawn, patient, facts);
            Building_Bed? bed = RestUtility.FindBedFor(patient, pawn, checkSocialProperness: false, ignoreOtherReservations: false, patient.GuestStatus)
                ?? RestUtility.FindBedFor(patient, pawn, checkSocialProperness: false, ignoreOtherReservations: true, patient.GuestStatus);
            if (bed == null)
                return new JobRefused(CareRules.NoFreeBed(facts.Name));
            Job job = JobMaker.MakeJob(JobDefOf.Rescue, patient, bed);
            job.count = 1;
            return new JobReady(job, CareRules.Rescuing(facts, new BedReading(bed.Position.x, bed.Position.z, bed.Medical)));
        }

        public static JobPlan Tend(Pawn pawn, Tend order)
        {
            Pawn? patient = Patient(pawn, order.Patient, out string unknown);
            if (patient == null)
                return new JobRefused(unknown);
            PatientFacts facts = ReadPatient(pawn, patient);
            string? refusal = CareRules.TendRefusal(facts, ReadCarer(pawn));
            if (refusal != null)
                return new JobRefused(refusal);
            Thing? medicine = HealthAIUtility.FindBestMedicine(pawn, patient);
            Job job = medicine == null
                ? JobMaker.MakeJob(JobDefOf.TendPatient, patient)
                : medicine.SpawnedParentOrMe != medicine
                    ? JobMaker.MakeJob(JobDefOf.TendPatient, patient, medicine, medicine.SpawnedParentOrMe)
                    : JobMaker.MakeJob(JobDefOf.TendPatient, patient, medicine);
            job.count = 1;
            job.draftedTend = pawn != patient && !patient.InBed();
            bool careAllowsMedicine = patient.playerSettings == null || patient.playerSettings.medCare > MedicalCareCategory.NoMeds;
            return new JobReady(job, CareRules.Tending(facts, medicine?.LabelNoCount ?? "", careAllowsMedicine));
        }

        private static JobPlan RescueUnderWay(Pawn pawn, Pawn patient, PatientFacts facts)
        {
            Job? rescue = pawn.CurJob;
            if (rescue == null || rescue.def != JobDefOf.Rescue || rescue.targetA.Thing != patient || rescue.targetB.Thing is not Building_Bed bed)
                return new JobRefused(CareRules.AlreadyCarrying(facts.Name));
            Job sameRescue = JobMaker.MakeJob(JobDefOf.Rescue, patient, bed);
            sameRescue.count = 1;
            return new JobReady(sameRescue, CareRules.Rescuing(facts, new BedReading(bed.Position.x, bed.Position.z, bed.Medical)));
        }

        private static Pawn? Patient(Pawn pawn, string asked, out string refusal)
        {
            List<Pawn> colonists = pawn.Map.mapPawns.FreeColonistsSpawned.Concat(CarriedColonists(pawn.Map)).ToList();
            List<Person> people = colonists.Select(People.Of).ToList();
            refusal = "";
            switch (NameMatching.FindPerson(asked, people))
            {
                case PersonFound found:
                    return colonists.First(colonist => colonist.thingIDNumber == found.Person.Id);
                case SeveralFound several:
                    refusal = SpeechRules.SeveralNamed(asked, several.Names);
                    return null;
                default:
                    refusal = CareRules.NoColonistNamed(asked, people.Select(person => person.Name).Distinct().ToList());
                    return null;
            }
        }

        private static IEnumerable<Pawn> CarriedColonists(Map map)
        {
            return map.mapPawns.AllPawnsSpawned.Select(holder => holder.carryTracker?.CarriedThing).OfType<Pawn>().Where(carried => carried.IsFreeColonist);
        }

        private static PatientFacts ReadPatient(Pawn pawn, Pawn patient)
        {
            bool isYou = patient == pawn;
            Pawn? carrier = (patient.ParentHolder as Pawn_CarryTracker)?.pawn;
            return new PatientFacts(patient.Name.ToStringShort, isYou)
            {
                Carrier = CarrierOf(pawn, carrier),
                Downed = patient.Downed,
                InBed = patient.InBed(),
                NeedsTending = patient.health.HasHediffsNeedingTend(),
                NoMedicalCare = patient.playerSettings?.medCare == MedicalCareCategory.NoCare,
                InMentalBreak = patient.InAggroMentalState,
                Reachable = isYou || carrier != null || pawn.CanReach(patient, PathEndMode.Touch, Danger.Deadly),
                ClaimedByOther = !isYou && carrier == null && !pawn.CanReserve(patient),
                HostilesNear = GenAI.EnemyIsNear(carrier ?? patient, CareRules.HostilesNearCells),
            };
        }

        private static PatientCarrier CarrierOf(Pawn pawn, Pawn? carrier)
        {
            if (carrier == null)
                return new NotCarried();
            if (carrier == pawn)
                return new CarriedByYou();
            string name = carrier.LabelShort.StripTags();
            return carrier.HostileTo(Faction.OfPlayer) ? new CarriedByHostile(name) : new CarriedByFriend(name);
        }

        private static CarerFacts ReadCarer(Pawn pawn)
        {
            return new CarerFacts
            {
                CanManipulate = pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation),
                DoctorWorkDisabled = pawn.WorkTypeIsDisabled(WorkTypeDefOf.Doctor),
                SelfTendOff = pawn.playerSettings != null && !pawn.playerSettings.selfTend,
            };
        }
    }
}
