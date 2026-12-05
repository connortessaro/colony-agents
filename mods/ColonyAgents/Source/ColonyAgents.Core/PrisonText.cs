using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public static class PrisonText
    {
        public const int MostDownedHostilesShown = 10;
        public const int BestSkillsShown = 3;

        public static string Section(PrisonFacts prison, IReadOnlyList<OverseenColonist> colonists)
        {
            if (prison.Prisoners.Count == 0 && prison.DownedHostiles.Count == 0)
                return "";
            var text = new StringBuilder();
            text.Append("Prisoners: ").Append(prison.Prisoners.Count == 0 ? "none" : prison.Prisoners.Count.ToString()).Append('\n');
            foreach (OverseenPrisoner prisoner in prison.Prisoners)
                AppendPrisoner(text, prisoner);
            text.Append(BedsLine(prison.Beds)).Append('\n');
            AppendDownedHostiles(text, prison.DownedHostiles);
            text.Append(WardensLine(colonists)).Append('\n');
            return text.ToString();
        }

        private static void AppendPrisoner(StringBuilder text, OverseenPrisoner prisoner)
        {
            text.Append("  ").Append(prisoner.Name).Append(", ").Append(prisoner.Kind).Append(" of ").Append(prisoner.Faction).Append(", ")
                .Append(RecruitText(prisoner)).Append(". Interaction: ").Append(prisoner.Interaction).Append(". ")
                .Append(SecureText(prisoner)).Append(".\n");
            string skills = BestSkills(prisoner.Skills);
            if (skills.Length > 0)
                text.Append("    Best skills: ").Append(skills).Append('\n');
            string? health = MedicalText.HealthLine(prisoner.Downed, prisoner.Bed, prisoner.Conditions, prisoner.HoursUntilBleedingOut);
            if (health != null)
                text.Append("    ").Append(health).Append('\n');
        }

        private static string RecruitText(OverseenPrisoner prisoner)
        {
            if (!prisoner.Recruitable)
                return "unrecruitable";
            if (prisoner.Resistance is not float resistance)
                return "recruitable, resistance unknown yet";
            if (resistance <= 0)
                return "recruitable, resistance 0, ready to recruit";
            return "recruitable, resistance " + resistance.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static string SecureText(OverseenPrisoner prisoner)
        {
            if (prisoner.Escaping)
                return "Not secure: trying to escape now";
            if (!prisoner.InPrisonRoom)
                return "Not secure: not in a prison room, so they can walk away";
            return "Secure in a prison room";
        }

        private static string BedsLine(IReadOnlyList<PrisonBedReading> beds)
        {
            if (beds.Count == 0)
                return "Prison beds: none; " + PrisonRules.HowToMakeAPrisonBed;
            return "Prison beds: " + string.Join(", ", beds.Select(bed => PrisonRules.Cell(bed.X, bed.Z) + " " + (bed.Owner.Length > 0 ? bed.Owner : "free")));
        }

        private static void AppendDownedHostiles(StringBuilder text, IReadOnlyList<CaptureCandidate> downed)
        {
            if (downed.Count == 0)
            {
                text.Append("Downed hostiles that can be captured: none\n");
                return;
            }
            text.Append("Downed hostiles that can be captured, nearest first:\n");
            foreach (CaptureCandidate hostile in downed.Take(MostDownedHostilesShown))
            {
                text.Append("  ").Append(hostile.Name).Append(", ").Append(hostile.Kind).Append(" of ").Append(hostile.Faction)
                    .Append(" at ").Append(PrisonRules.Cell(hostile.X, hostile.Z)).Append(", ").Append(hostile.Recruitable ? "recruitable" : "unrecruitable");
                if (hostile.HoursUntilBleedingOut is int hours)
                    text.Append(", ").Append(MedicalText.BleedsOutText(hours));
                string skills = BestSkills(hostile.Skills);
                if (skills.Length > 0)
                    text.Append(". Best skills: ").Append(skills);
                text.Append('\n');
            }
            if (downed.Count > MostDownedHostilesShown)
                text.Append("  and ").Append(downed.Count - MostDownedHostilesShown).Append(" more\n");
        }

        private static string WardensLine(IReadOnlyList<OverseenColonist> colonists)
        {
            List<string> wardens = colonists.Where(colonist => PrisonRules.IsWarden(colonist.Work)).Select(colonist => colonist.Name).ToList();
            if (wardens.Count == 0)
                return "Warden work: nobody; wardens feed prisoners and talk to them, so I give a colonist Warden with set_work";
            return "Warden work: " + string.Join(", ", wardens);
        }

        private static string BestSkills(IReadOnlyList<SkillReading> skills)
        {
            return string.Join(", ", skills.Where(skill => !skill.CannotDo)
                .OrderByDescending(skill => skill.Level)
                .Take(BestSkillsShown)
                .Select(skill => skill.Passion.Length > 0 ? skill.Name + " " + skill.Level + " (" + skill.Passion + ")" : skill.Name + " " + skill.Level));
        }
    }
}
