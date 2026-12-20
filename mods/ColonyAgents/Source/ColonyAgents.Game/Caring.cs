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

        private static Pawn? Patient(Pawn pawn, string asked, out string refusal)
        {
            List<Pawn> colonists = pawn.Map.mapPawns.FreeColonistsSpawned.ToList();
            List<string> names = colonists.Select(colonist => colonist.Name.ToStringShort).Distinct().ToList();
            IReadOnlyList<string> matching = NameMatching.Matching(asked, names);
            refusal = matching.Count == 0 ? CareRules.NoColonistNamed(asked, names)
                : matching.Count > 1 ? SpeechRules.SeveralNamed(asked, matching)
                : "";
            return matching.Count == 1 ? colonists.First(colonist => colonist.Name.ToStringShort == matching[0]) : null;
        }

        private static PatientFacts ReadPatient(Pawn pawn, Pawn patient)
        {
            bool isYou = patient == pawn;
            return new PatientFacts(patient.Name.ToStringShort, isYou)
            {
                Downed = patient.Downed,
                InBed = patient.InBed(),
                NeedsTending = patient.health.HasHediffsNeedingTend(),
                NoMedicalCare = patient.playerSettings?.medCare == MedicalCareCategory.NoCare,
                InMentalBreak = patient.InAggroMentalState,
                Reachable = isYou || pawn.CanReach(patient, PathEndMode.Touch, Danger.Deadly),
                ClaimedByOther = !isYou && !pawn.CanReserve(patient),
                HostilesNear = GenAI.EnemyIsNear(patient, CareRules.HostilesNearCells),
            };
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
