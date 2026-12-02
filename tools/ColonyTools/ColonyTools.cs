using System;
using System.Collections.Generic;
using System.Linq;
using RimBridgeServer.Sdk;
using RimWorld;
using Verse;

namespace ColonyTools
{
    public partial class ColonyBridgeTools
    {
        private const float SmallestBleedRate = 0.0001f;

        [Tool(
            "colony/pawn_status",
            Description = "Read health, mood, needs, current job and work priorities of one colonist or of every free colonist on the current map.",
            ResultDescription = "Returns success, message and pawns. bleedRatePerDay, pain, moodPercent and needs are percents (0-100, bleeding can pass 100). hoursUntilBleedOut is null when the pawn is not bleeding.")]
        public static object PawnStatus(
            [ToolParameter(Description = "Colonist name. Leave empty for every free colonist on the current map.", DefaultValue = "")] string pawn = "")
        {
            if (Current.Game == null)
                return Failure("No game is loaded.");

            List<Pawn> pawns;
            if (string.IsNullOrWhiteSpace(pawn))
            {
                if (Find.CurrentMap == null)
                    return Failure("No map is open.");
                pawns = Find.CurrentMap.mapPawns.FreeColonists;
            }
            else
            {
                var colonist = FindColonist(pawn);
                if (colonist == null)
                    return UnknownPawn(pawn);
                pawns = new List<Pawn> { colonist };
            }

            return new
            {
                success = true,
                message = $"Status of {pawns.Count} colonist(s).",
                pawns = pawns.Select(DescribePawn).ToList()
            };
        }

        [Tool(
            "colony/set_work_priority",
            Description = "Set one colonist's priority for one work type. 1 is the highest priority, 4 the lowest, 0 turns the work off.",
            ResultDescription = "Returns success, message, pawn, workType and the priority read back from the game.")]
        public static object SetWorkPriority(
            [ToolParameter(Description = "Colonist name.", Required = true)] string pawn,
            [ToolParameter(Description = "Work type defName or label, any case, for example Cooking or cook.", Required = true)] string workType,
            [ToolParameter(Description = "Priority 0 to 4. 0 is off, 1 is highest.", Required = true)] int priority)
        {
            if (Current.Game == null)
                return Failure("No game is loaded.");

            var colonist = FindColonist(pawn);
            if (colonist == null)
                return UnknownPawn(pawn);

            var work = FindWorkType(workType);
            if (work == null)
            {
                var knownWorkTypes = DefDatabase<WorkTypeDef>.AllDefsListForReading.Select(def => def.defName);
                return Failure($"Unknown work type '{workType}'. Known work types: {string.Join(", ", knownWorkTypes)}.");
            }

            if (priority < 0 || priority > 4)
                return Failure($"Priority {priority} is out of range. Use 0 (off) or 1 (highest) to 4 (lowest).");

            if (colonist.WorkTypeIsDisabled(work))
                return Failure($"{colonist.LabelShort} is incapable of {work.labelShort} ({work.defName}), so its priority cannot be set.");

            if (colonist.workSettings == null || !colonist.workSettings.EverWork)
                return Failure($"{colonist.LabelShort} has no work settings.");

            colonist.workSettings.SetPriority(work, priority);
            var priorityReadBack = colonist.workSettings.GetPriority(work);

            var message = $"Set {colonist.LabelShort} {work.defName} to {priority}. The game now reads {priorityReadBack}.";
            if (!Find.PlaySettings.useWorkPriorities && priority > 0)
                message += " Manual priorities are off in the game, so every active work type counts as priority 3. Turn on manual priorities in the Work tab for 1 to 4 to matter.";

            return new
            {
                success = true,
                message,
                pawn = colonist.LabelShort,
                workType = work.defName,
                priority = priorityReadBack
            };
        }

        [Tool(
            "colony/start_research",
            Description = "Make a research project the current project, as the Start button in the Research tab does.",
            ResultDescription = "Returns success, message, and the project defName and label read back from the research manager.")]
        public static object StartResearch(
            [ToolParameter(Description = "Research project defName or label, any case, for example Electricity.", Required = true)] string project)
        {
            if (Current.Game == null)
                return Failure("No game is loaded.");

            var research = FindResearchProject(project);
            if (research == null)
            {
                var startableProjects = DefDatabase<ResearchProjectDef>.AllDefsListForReading
                    .Where(def => def.CanStartNow)
                    .Select(def => def.defName);
                return Failure($"Unknown research project '{project}'. Projects that can start now: {string.Join(", ", startableProjects)}.");
            }

            if (research.IsFinished)
                return Failure($"{research.LabelCap} is already finished.");

            var missingPrerequisites = MissingPrerequisites(research);
            if (missingPrerequisites.Count > 0)
                return Failure($"{research.LabelCap} needs these projects finished first: {string.Join(", ", missingPrerequisites)}.");

            if (!research.CanStartNow)
                return Failure($"{research.LabelCap} cannot start now: {ReasonProjectCannotStart(research)}");

            Find.ResearchManager.SetCurrentProject(research);
            var currentProject = Find.ResearchManager.GetProject(research.knowledgeCategory);

            if (currentProject != research)
            {
                return new
                {
                    success = false,
                    message = $"The research manager did not take {research.LabelCap}. The current project is {currentProject?.defName ?? "none"}.",
                    project = currentProject?.defName,
                    label = currentProject?.LabelCap.ToString()
                };
            }

            return new
            {
                success = true,
                message = $"Now researching {currentProject.LabelCap}.",
                project = currentProject.defName,
                label = currentProject.LabelCap.ToString()
            };
        }

        private static object DescribePawn(Pawn pawn)
        {
            var hediffSet = pawn.health.hediffSet;
            var bleedRate = hediffSet.BleedRateTotal;
            double? hoursUntilBleedOut = null;
            if (bleedRate >= SmallestBleedRate)
                hoursUntilBleedOut = Math.Round((double)HealthUtility.TicksUntilDeathDueToBloodLoss(pawn) / GenDate.TicksPerHour, 1);

            return new
            {
                name = pawn.LabelShort,
                downed = pawn.Downed,
                inBed = pawn.InBed(),
                job = pawn.jobs?.curDriver?.GetReport(),
                bleedRatePerDay = Percent(bleedRate),
                hoursUntilBleedOut,
                pain = Percent(hediffSet.PainTotal),
                moodPercent = pawn.needs?.mood == null ? (int?)null : Percent(pawn.needs.mood.CurLevelPercentage),
                needs = DescribeNeeds(pawn),
                hediffs = hediffSet.hediffs.Where(hediff => hediff.Visible).Select(DescribeHediff).ToList(),
                incapableWork = pawn.GetDisabledWorkTypes().Select(work => work.defName).ToList(),
                workPriorities = DescribeWorkPriorities(pawn)
            };
        }

        private static object DescribeHediff(Hediff hediff)
        {
            return new
            {
                label = hediff.LabelCap,
                part = hediff.Part?.LabelCap,
                severity = Math.Round((double)hediff.Severity, 2),
                tended = hediff.IsTended(),
                bleeding = hediff.Bleeding
            };
        }

        private static Dictionary<string, int> DescribeNeeds(Pawn pawn)
        {
            var needs = new Dictionary<string, int>();
            if (pawn.needs == null)
                return needs;

            foreach (var need in pawn.needs.AllNeeds)
            {
                var label = needs.ContainsKey(need.LabelCap) ? need.def.defName : need.LabelCap;
                needs[label] = Percent(need.CurLevelPercentage);
            }
            return needs;
        }

        private static Dictionary<string, int> DescribeWorkPriorities(Pawn pawn)
        {
            var priorities = new Dictionary<string, int>();
            if (pawn.workSettings == null || !pawn.workSettings.EverWork)
                return priorities;

            foreach (var work in DefDatabase<WorkTypeDef>.AllDefsListForReading)
            {
                if (!pawn.WorkTypeIsDisabled(work))
                    priorities[work.defName] = pawn.workSettings.GetPriority(work);
            }
            return priorities;
        }

        private static List<string> MissingPrerequisites(ResearchProjectDef research)
        {
            var prerequisites = research.prerequisites ?? new List<ResearchProjectDef>();
            var hiddenPrerequisites = research.hiddenPrerequisites ?? new List<ResearchProjectDef>();
            return prerequisites.Concat(hiddenPrerequisites)
                .Where(prerequisite => !prerequisite.IsFinished)
                .Select(prerequisite => prerequisite.defName)
                .ToList();
        }

        private static string ReasonProjectCannotStart(ResearchProjectDef research)
        {
            if (!research.TechprintRequirementMet)
                return $"it needs {research.TechprintCount} techprints applied, {research.TechprintsApplied} are applied.";
            if (research.requiredResearchBuilding != null && !research.PlayerHasAnyAppropriateResearchBench)
                return $"it needs a {research.requiredResearchBuilding.label}.";
            if (research.IsHidden)
                return "it is still hidden.";
            return "a requirement in the Research tab is not met (mechanitor, studied or inspected things).";
        }

        private static Pawn FindColonist(string name)
        {
            return PawnsFinder.AllMaps_FreeColonists.FirstOrDefault(pawn =>
                SameText(pawn.LabelShort, name)
                || SameText(pawn.Name?.ToStringShort, name)
                || SameText(pawn.Name?.ToStringFull, name));
        }

        private static WorkTypeDef FindWorkType(string name)
        {
            return DefDatabase<WorkTypeDef>.AllDefsListForReading.FirstOrDefault(work =>
                SameText(work.defName, name)
                || SameText(work.label, name)
                || SameText(work.labelShort, name));
        }

        private static ResearchProjectDef FindResearchProject(string name)
        {
            return DefDatabase<ResearchProjectDef>.AllDefsListForReading.FirstOrDefault(research =>
                SameText(research.defName, name)
                || SameText(research.label, name));
        }

        private static object UnknownPawn(string name)
        {
            var colonistNames = PawnsFinder.AllMaps_FreeColonists.Select(pawn => pawn.LabelShort).ToList();
            return new
            {
                success = false,
                message = $"No free colonist named '{name}'. Colonists: {string.Join(", ", colonistNames)}.",
                colonists = colonistNames
            };
        }

        private static object Failure(string message)
        {
            return new { success = false, message };
        }

        private static bool SameText(string left, string right)
        {
            return string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static int Percent(float fraction)
        {
            return (int)Math.Round(fraction * 100f);
        }
    }
}
