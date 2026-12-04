using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum BedKind { None, Plain, Medical }

    public sealed record CareCondition(string Label, string Part)
    {
        public int BleedingPercentPerDay { get; init; }
        public bool Tended { get; init; }
        public bool NeedsTending { get; init; }
        public int? LethalPercent { get; init; }
        public int? ImmunityPercent { get; init; }
    }

    public sealed record BedReading(int X, int Z, bool Medical);

    public static class MedicalText
    {
        public const int MostConditionsShown = 6;
        public const int MostBedsShown = 12;

        public static string? HealthLine(OverseenColonist colonist)
        {
            if (!colonist.Downed && colonist.Conditions.Count == 0)
                return null;
            var parts = new List<string>();
            string state = StateText(colonist);
            if (state.Length > 0)
                parts.Add(state);
            if (colonist.HoursUntilBleedingOut is int hours)
                parts.Add("bleeds to death in about " + hours + (hours == 1 ? " hour" : " hours") + " unless tended");
            parts.AddRange(colonist.Conditions.Take(MostConditionsShown).Select(ConditionText));
            if (colonist.Conditions.Count > MostConditionsShown)
                parts.Add("and " + (colonist.Conditions.Count - MostConditionsShown) + " more");
            return "Health: " + string.Join("; ", parts);
        }

        private static string StateText(OverseenColonist colonist)
        {
            string bed = colonist.Bed switch
            {
                BedKind.Medical => "in a medical bed",
                BedKind.Plain => "in a bed that is not medical",
                _ => colonist.Downed ? "not in a bed" : "",
            };
            return colonist.Downed ? "downed, " + bed : bed;
        }

        private static string ConditionText(CareCondition condition)
        {
            string name = condition.Part.Length > 0 ? condition.Label + " on " + condition.Part : condition.Label;
            var details = new List<string>();
            if (condition.LethalPercent is int lethal)
            {
                details.Add("severity " + lethal + "% of lethal");
                if (condition.ImmunityPercent is int immunity)
                    details.Add("immunity " + immunity + "%, " + (immunity >= lethal ? "ahead" : "behind"));
            }
            if (condition.BleedingPercentPerDay > 0)
                details.Add("bleeding " + condition.BleedingPercentPerDay + "% of blood a day");
            if (condition.Tended)
                details.Add("tended");
            else if (condition.NeedsTending)
                details.Add("needs tending");
            return details.Count == 0 ? name : name + " (" + string.Join(", ", details) + ")";
        }

        public static string MedicineLine(IReadOnlyList<MaterialAmount> medicine)
        {
            if (medicine.Count == 0)
                return "Medicine: none";
            return "Medicine: " + string.Join(", ", medicine.Select(kind => kind.Label + " " + kind.Count));
        }

        public static string BedsLine(IReadOnlyList<BedReading> beds)
        {
            if (beds.Count == 0)
                return "Beds: none";
            string shown = string.Join(", ", beds.Take(MostBedsShown).Select(bed => "(" + bed.X + "," + bed.Z + ")" + (bed.Medical ? " medical" : "")));
            return beds.Count > MostBedsShown ? "Beds: " + shown + " and " + (beds.Count - MostBedsShown) + " more" : "Beds: " + shown;
        }
    }
}
