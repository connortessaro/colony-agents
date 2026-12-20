using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record PatientFacts(string Name, bool IsYou)
    {
        public bool Downed { get; init; }
        public bool InBed { get; init; }
        public bool NeedsTending { get; init; }
        public bool NoMedicalCare { get; init; }
        public bool InMentalBreak { get; init; }
        public bool Reachable { get; init; } = true;
        public bool ClaimedByOther { get; init; }
        public bool HostilesNear { get; init; }
    }

    public sealed record CarerFacts
    {
        public bool CanManipulate { get; init; } = true;
        public bool DoctorWorkDisabled { get; init; }
        public bool SelfTendOff { get; init; }
    }

    public sealed record BedReading(int X, int Z, bool Medical);

    public static class CareRules
    {
        public const int HostilesNearCells = 25;

        public static string NoColonistNamed(string asked, IReadOnlyList<string> colonists)
        {
            return "no colonist named " + asked + " is on your map; the colonists here are " + string.Join(", ", colonists);
        }

        public static string? RescueRefusal(PatientFacts patient, CarerFacts you)
        {
            if (patient.IsYou)
                return "you cannot carry yourself";
            if (!patient.Downed)
                return patient.Name + " is not downed; only a downed colonist is carried to a bed";
            if (patient.InBed)
                return patient.Name + " is already in a bed";
            if (!you.CanManipulate)
                return "you cannot carry anyone: your hands are too hurt";
            if (!patient.Reachable)
                return "you cannot reach " + patient.Name;
            if (patient.ClaimedByOther)
                return AlreadyCaredFor(patient.Name);
            return null;
        }

        public static string NoFreeBed(string patient)
        {
            return "there is no free bed for " + patient + "; build a bed or free one";
        }

        public static string Rescuing(PatientFacts patient, BedReading bed)
        {
            string description = "carrying " + patient.Name + " to the " + (bed.Medical ? "medical bed" : "bed") + " at (" + bed.X + "," + bed.Z + ")";
            if (patient.HostilesNear)
                description += "; hostiles are within " + HostilesNearCells + " cells of " + patient.Name + ", so you may be shot on the way";
            return description;
        }

        public static string? TendRefusal(PatientFacts patient, CarerFacts you)
        {
            if (patient.NoMedicalCare)
                return Whose(patient) + " medical care is set to no care";
            if (!patient.NeedsTending)
                return (patient.IsYou ? "you have" : patient.Name + " has") + " nothing that needs tending now";
            if (!patient.IsYou && patient.InMentalBreak)
                return patient.Name + " is in a mental break and fights off doctors";
            if (you.DoctorWorkDisabled)
                return "you cannot do Doctor work";
            if (!you.CanManipulate)
                return "you cannot tend anyone: your hands are too hurt";
            if (patient.IsYou && you.SelfTendOff)
                return "self-tend is turned off for you, so you cannot tend yourself";
            if (!patient.Reachable)
                return "you cannot reach " + patient.Name;
            if (patient.ClaimedByOther)
                return AlreadyCaredFor(patient.Name);
            return null;
        }

        public static string Tending(PatientFacts patient, string medicine, bool careAllowsMedicine)
        {
            string tending = "tending " + (patient.IsYou ? "yourself" : patient.Name);
            if (medicine.Length > 0)
                return tending + " with " + medicine;
            if (careAllowsMedicine)
                return tending + " without medicine: none is within reach";
            return tending + " without medicine: " + Whose(patient) + " medical care allows none";
        }

        private static string Whose(PatientFacts patient)
        {
            return patient.IsYou ? "your" : patient.Name + "'s";
        }

        private static string AlreadyCaredFor(string patient)
        {
            return "another colonist is already carrying or tending " + patient;
        }
    }
}
