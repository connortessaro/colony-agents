using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record PatientFacts(string Name)
    {
        public bool Downed { get; init; }
        public bool InBed { get; init; }
        public bool NeedsTending { get; init; }
        public bool NoMedicalCare { get; init; }
        public bool InMentalBreak { get; init; }
    }

    public sealed record CarerFacts(string Name)
    {
        public bool Downed { get; init; }
        public bool InMentalState { get; init; }
        public bool CanManipulate { get; init; } = true;
        public bool CanReachPatient { get; init; } = true;
        public bool DoctorWorkDisabled { get; init; }
        public bool IsPatient { get; init; }
        public bool SelfTendOff { get; init; }
        public int MedicineSkill { get; init; }
        public int CellsAway { get; init; }
    }

    public static class CareRules
    {
        public const int HostilesNearCells = 25;

        public static string? RescueRefusal(PatientFacts patient)
        {
            if (!patient.Downed)
                return patient.Name + " is not downed; only a downed colonist is carried to a bed";
            if (patient.InBed)
                return patient.Name + " is already in a bed";
            return null;
        }

        public static string? WhyCannotRescue(CarerFacts carer, string patient)
        {
            if (carer.IsPatient)
                return "cannot carry themselves";
            if (carer.Downed)
                return "is down";
            if (carer.InMentalState)
                return "is in a mental break";
            if (!carer.CanManipulate)
                return "cannot carry anyone: their hands are too hurt";
            if (!carer.CanReachPatient)
                return "cannot reach " + patient;
            return null;
        }

        public static CarerFacts? NearestRescuer(IReadOnlyList<CarerFacts> carers, string patient)
        {
            return carers.Where(carer => WhyCannotRescue(carer, patient) == null).OrderBy(carer => carer.CellsAway).FirstOrDefault();
        }

        public static Refused NobodyCanRescue(IReadOnlyList<CarerFacts> carers, string patient)
        {
            return new Refused("no colonist can rescue " + patient + Causes(carers.Select(carer => (carer.Name, WhyCannotRescue(carer, patient)))));
        }

        public static string NoFreeBed(string patient)
        {
            return "there is no free bed for " + patient + "; build a bed or free one";
        }

        public static Done Rescuing(string rescuer, string patient, BedReading bed, bool hostilesNearPatient)
        {
            string kind = bed.Medical ? "medical bed" : "bed";
            string description = rescuer + " carries " + patient + " to the " + kind + " at (" + bed.X + "," + bed.Z + ")";
            if (hostilesNearPatient)
                description += "; hostiles are within " + HostilesNearCells + " cells of " + patient + ", so " + rescuer + " may be shot on the way";
            return new Done(description);
        }

        public static string? TendRefusal(PatientFacts patient)
        {
            if (patient.NoMedicalCare)
                return patient.Name + "'s medical care is set to no care";
            if (!patient.NeedsTending)
                return patient.Name + " has nothing that needs tending now";
            if (patient.InMentalBreak)
                return patient.Name + " is in a mental break and fights off doctors";
            return null;
        }

        public static string? WhyCannotTend(CarerFacts carer, string patient)
        {
            if (carer.Downed)
                return "is down";
            if (carer.InMentalState)
                return "is in a mental break";
            if (carer.DoctorWorkDisabled)
                return "cannot do Doctor work";
            if (!carer.CanManipulate)
                return "cannot tend: their hands are too hurt";
            if (carer.IsPatient && carer.SelfTendOff)
                return "has self-tend turned off";
            if (!carer.CanReachPatient)
                return "cannot reach " + patient;
            return null;
        }

        public static CarerFacts? BestDoctor(IReadOnlyList<CarerFacts> carers, string patient)
        {
            return carers.Where(carer => !carer.IsPatient && WhyCannotTend(carer, patient) == null)
                .OrderByDescending(carer => carer.MedicineSkill)
                .ThenBy(carer => carer.CellsAway)
                .FirstOrDefault();
        }

        public static Refused NobodyCanTend(IReadOnlyList<CarerFacts> carers, string patient)
        {
            return new Refused("no colonist can tend " + patient + Causes(carers.Where(carer => !carer.IsPatient).Select(carer => (carer.Name, WhyCannotTend(carer, patient)))));
        }

        public static Done Tending(string doctor, int medicineSkill, string patient, string medicine, bool careAllowsMedicine)
        {
            string with;
            if (medicine.Length > 0)
                with = "with " + medicine;
            else if (careAllowsMedicine)
                with = "without medicine: none is within reach";
            else
                with = "without medicine: " + patient + "'s medical care allows none";
            return new Done(doctor + " (Medicine " + medicineSkill + ") tends " + patient + " now " + with);
        }

        private static string Causes(IEnumerable<(string Name, string? Cause)> carers)
        {
            List<string> causes = carers.Where(carer => carer.Cause != null).Select(carer => carer.Name + " " + carer.Cause).ToList();
            return causes.Count == 0 ? ": there is no other colonist" : ": " + string.Join("; ", causes);
        }
    }
}
