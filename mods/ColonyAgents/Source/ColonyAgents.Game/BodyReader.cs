using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class BodyReader
    {
        public static IReadOnlyList<string> Backstories(Pawn pawn)
        {
            var titles = new List<string>();
            if (pawn.story?.Childhood != null)
                titles.Add(pawn.story.Childhood.TitleCapFor(pawn.gender));
            if (pawn.story?.Adulthood != null)
                titles.Add(pawn.story.Adulthood.TitleCapFor(pawn.gender));
            return titles;
        }

        public static IReadOnlyList<string> Traits(Pawn pawn)
        {
            if (pawn.story == null)
                return Array.Empty<string>();
            return pawn.story.traits.allTraits.Select(trait => trait.LabelCap.ToString()).ToList();
        }

        public static int HealthPercent(Pawn pawn)
        {
            return (int)Math.Round(pawn.health.summaryHealth.SummaryHealthPercent * 100f, MidpointRounding.AwayFromZero);
        }

        public static IReadOnlyList<ConditionReading> Conditions(Pawn pawn)
        {
            return Readings(pawn.health.hediffSet.hediffs.Where(hediff => hediff.Visible));
        }

        public static IReadOnlyList<ConditionReading> VisibleWounds(Pawn pawn)
        {
            return Readings(pawn.health.hediffSet.hediffs.Where(hediff => hediff.Visible && hediff is Hediff_Injury));
        }

        private static IReadOnlyList<ConditionReading> Readings(IEnumerable<Hediff> hediffs)
        {
            return hediffs
                .Select(hediff => new ConditionReading(
                    hediff.LabelCap.ToString(),
                    hediff.Part != null ? hediff.Part.LabelCap.ToString() : "",
                    SeverityText(hediff),
                    hediff.Bleeding,
                    hediff.TendableNow()))
                .ToList();
        }

        private static string SeverityText(Hediff hediff)
        {
            if (hediff is Hediff_Injury)
                return "damage " + hediff.Severity.ToString("0.#");
            return hediff.SeverityLabel ?? "";
        }

        public static IReadOnlyList<CareCondition> CareConditions(Pawn pawn)
        {
            return pawn.health.hediffSet.hediffs
                .Where(MattersForCare)
                .OrderByDescending(hediff => hediff.BleedRateScaled)
                .Select(CareReading)
                .ToList();
        }

        private static bool MattersForCare(Hediff hediff)
        {
            if (!hediff.Visible || !hediff.def.isBad || hediff.def.chronic || hediff.IsPermanent())
                return false;
            if (hediff is Hediff_MissingPart missingPart)
                return missingPart.IsFresh;
            return hediff is Hediff_Injury
                || hediff.Bleeding
                || hediff.def.tendable
                || hediff.def.lethalSeverity > 0
                || hediff.TryGetComp<HediffComp_Immunizable>() != null;
        }

        private static CareCondition CareReading(Hediff hediff)
        {
            HediffComp_Immunizable? immunizable = hediff.TryGetComp<HediffComp_Immunizable>();
            return new CareCondition(hediff.Label, hediff.Part?.Label ?? "")
            {
                BleedingPercentPerDay = Percent(hediff.BleedRateScaled),
                Tended = hediff.IsTended(),
                NeedsTending = hediff.TendableNow(),
                LethalPercent = hediff.def.lethalSeverity > 0 ? Percent(hediff.Severity / hediff.def.lethalSeverity) : null,
                ImmunityPercent = immunizable != null ? Percent(immunizable.Immunity) : null,
            };
        }

        public static BedKind Bed(Pawn pawn)
        {
            Building_Bed? bed = pawn.CurrentBed();
            if (bed == null)
                return BedKind.None;
            return bed.Medical ? BedKind.Medical : BedKind.Plain;
        }

        public static int? HoursUntilBleedingOut(Pawn pawn)
        {
            int ticks = HealthUtility.TicksUntilDeathDueToBloodLoss(pawn);
            if (ticks == int.MaxValue)
                return null;
            return Math.Max(1, (int)Math.Round(ticks / (double)GenDate.TicksPerHour));
        }

        private static int Percent(float fraction)
        {
            return (int)Math.Round(fraction * 100f, MidpointRounding.AwayFromZero);
        }

        public static IReadOnlyList<CapacityReading> ImpairedCapacities(Pawn pawn)
        {
            var impaired = new List<CapacityReading>();
            foreach (PawnCapacityDef capacity in DefDatabase<PawnCapacityDef>.AllDefsListForReading)
            {
                if (pawn.RaceProps.Humanlike && !capacity.showOnHumanlikes)
                    continue;
                int percent = (int)Math.Round(pawn.health.capacities.GetLevel(capacity) * 100f, MidpointRounding.AwayFromZero);
                if (percent < 100)
                    impaired.Add(new CapacityReading(capacity.LabelCap.ToString(), percent));
            }
            return impaired;
        }

        public static IReadOnlyList<SkillReading> Skills(Pawn pawn)
        {
            if (pawn.skills == null)
                return Array.Empty<SkillReading>();
            return pawn.skills.skills
                .Select(skill => new SkillReading(skill.def.LabelCap.ToString(), skill.Level, PassionText(skill.passion), skill.TotallyDisabled))
                .ToList();
        }

        private static string PassionText(Passion passion)
        {
            switch (passion)
            {
                case Passion.Minor: return "minor passion";
                case Passion.Major: return "major passion";
                default: return "";
            }
        }

        public static IReadOnlyList<GearReading> Gear(Pawn pawn)
        {
            var gear = new List<GearReading>();
            if (pawn.equipment != null)
                foreach (ThingWithComps held in pawn.equipment.AllEquipmentListForReading)
                    gear.Add(new GearReading("holding", held.LabelNoCount.CapitalizeFirst(), 1));
            if (pawn.apparel != null)
                foreach (Apparel worn in pawn.apparel.WornApparel)
                    gear.Add(new GearReading("wearing", worn.LabelNoCount.CapitalizeFirst(), 1));
            if (pawn.inventory != null)
                foreach (Thing carried in pawn.inventory.innerContainer)
                    gear.Add(new GearReading("carrying", carried.LabelNoCount.CapitalizeFirst(), carried.stackCount));
            return gear;
        }
    }
}
