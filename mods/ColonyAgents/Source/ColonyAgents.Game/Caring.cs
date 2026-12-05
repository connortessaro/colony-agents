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
        public static ActionResult Rescue(List<Pawn> colonists, RescueColonist order)
        {
            Pawn? patient = Colonists.Named(colonists, order.Patient);
            if (patient == null)
                return Colonists.NoneNamed(colonists, order.Patient);
            string patientName = patient.Name.ToStringShort;
            string? refusal = CareRules.RescueRefusal(new PatientFacts(patientName) { Downed = patient.Downed, InBed = patient.InBed() });
            if (refusal != null)
                return new Refused(refusal);

            Pawn? rescuer;
            if (order.Rescuer.Length > 0)
            {
                rescuer = Colonists.Named(colonists, order.Rescuer);
                if (rescuer == null)
                    return Colonists.NoneNamed(colonists, order.Rescuer);
                string? cannot = CareRules.WhyCannotRescue(ReadCarer(rescuer, patient), patientName);
                if (cannot != null)
                    return new Refused(rescuer.Name.ToStringShort + " " + cannot);
            }
            else
            {
                List<CarerFacts> carers = colonists.Where(each => each != patient).Select(each => ReadCarer(each, patient)).ToList();
                CarerFacts? nearest = CareRules.NearestRescuer(carers, patientName);
                if (nearest == null)
                    return CareRules.NobodyCanRescue(carers, patientName);
                rescuer = Colonists.Named(colonists, nearest.Name)!;
            }

            if (!rescuer.CanReserve(patient, 1, -1, null, true))
                return new Refused(AlreadyCaredFor(patientName));
            Building_Bed? bed = RestUtility.FindBedFor(patient, rescuer, checkSocialProperness: false, ignoreOtherReservations: false, patient.GuestStatus)
                ?? RestUtility.FindBedFor(patient, rescuer, checkSocialProperness: false, ignoreOtherReservations: true, patient.GuestStatus);
            if (bed == null)
                return new Refused(CareRules.NoFreeBed(patientName));
            Job job = JobMaker.MakeJob(JobDefOf.Rescue, patient, bed);
            job.count = 1;
            if (!rescuer.jobs.TryTakeOrderedJob(job, JobTag.Misc))
                return Arming.GameDidNotStartIt(rescuer);
            var bedReading = new BedReading(bed.Position.x, bed.Position.z, bed.Medical);
            return CareRules.Rescuing(rescuer.Name.ToStringShort, patientName, bedReading, GenAI.EnemyIsNear(patient, CareRules.HostilesNearCells));
        }

        public static ActionResult Tend(List<Pawn> colonists, TendColonist order)
        {
            Pawn? patient = Colonists.Named(colonists, order.Patient);
            if (patient == null)
                return Colonists.NoneNamed(colonists, order.Patient);
            string patientName = patient.Name.ToStringShort;
            var patientFacts = new PatientFacts(patientName)
            {
                NeedsTending = patient.health.HasHediffsNeedingTend(),
                NoMedicalCare = patient.playerSettings?.medCare == MedicalCareCategory.NoCare,
                InMentalBreak = patient.InAggroMentalState,
            };
            string? refusal = CareRules.TendRefusal(patientFacts);
            if (refusal != null)
                return new Refused(refusal);

            Pawn? doctor;
            if (order.Doctor.Length > 0)
            {
                doctor = Colonists.Named(colonists, order.Doctor);
                if (doctor == null)
                    return Colonists.NoneNamed(colonists, order.Doctor);
                string? cannot = CareRules.WhyCannotTend(ReadCarer(doctor, patient), patientName);
                if (cannot != null)
                    return new Refused(doctor.Name.ToStringShort + " " + cannot);
            }
            else
            {
                List<CarerFacts> carers = colonists.Select(each => ReadCarer(each, patient)).ToList();
                CarerFacts? best = CareRules.BestDoctor(carers, patientName);
                if (best == null)
                    return CareRules.NobodyCanTend(carers, patientName);
                doctor = Colonists.Named(colonists, best.Name)!;
            }

            if (doctor != patient && !doctor.CanReserve(patient, 1, -1, null, true))
                return new Refused(AlreadyCaredFor(patientName));
            Thing? medicine = HealthAIUtility.FindBestMedicine(doctor, patient);
            Job job = medicine == null
                ? JobMaker.MakeJob(JobDefOf.TendPatient, patient)
                : medicine.SpawnedParentOrMe != medicine
                    ? JobMaker.MakeJob(JobDefOf.TendPatient, patient, medicine, medicine.SpawnedParentOrMe)
                    : JobMaker.MakeJob(JobDefOf.TendPatient, patient, medicine);
            job.count = 1;
            job.draftedTend = doctor != patient && !patient.InBed();
            if (!doctor.jobs.TryTakeOrderedJob(job, JobTag.Misc))
                return Arming.GameDidNotStartIt(doctor);
            bool careAllowsMedicine = patient.playerSettings == null || patient.playerSettings.medCare > MedicalCareCategory.NoMeds;
            int skill = doctor.skills?.GetSkill(SkillDefOf.Medicine)?.Level ?? 0;
            return CareRules.Tending(doctor.Name.ToStringShort, skill, patientName, medicine?.LabelNoCount ?? "", careAllowsMedicine);
        }

        private static CarerFacts ReadCarer(Pawn carer, Pawn patient)
        {
            return new CarerFacts(carer.Name.ToStringShort)
            {
                Downed = carer.Downed,
                InMentalState = carer.InMentalState,
                CanManipulate = carer.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation),
                CanReachPatient = carer == patient || carer.CanReach(patient, PathEndMode.Touch, Danger.Deadly),
                DoctorWorkDisabled = carer.WorkTypeIsDisabled(WorkTypeDefOf.Doctor),
                IsPatient = carer == patient,
                SelfTendOff = carer.playerSettings != null && !carer.playerSettings.selfTend,
                MedicineSkill = carer.skills?.GetSkill(SkillDefOf.Medicine)?.Level ?? 0,
                CellsAway = (int)carer.Position.DistanceTo(patient.Position),
            };
        }

        private static string AlreadyCaredFor(string patient)
        {
            return "another colonist is already carrying or tending " + patient;
        }
    }
}
