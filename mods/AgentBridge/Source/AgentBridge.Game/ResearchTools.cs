using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using Verse;

namespace AgentBridge.Game
{
    public static class ResearchTools
    {
        public static ToolResult StartResearch(Json arguments)
        {
            if (Current.Game == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No game is loaded.", "Load a save first."));
            }
            string wanted = arguments.TextOrNull("project")!;
            ResearchProjectDef? research = DefDatabase<ResearchProjectDef>.AllDefsListForReading
                .FirstOrDefault(project => ResearchRules.Matches(wanted, project.defName, project.label));
            if (research == null)
            {
                IEnumerable<string> startable = DefDatabase<ResearchProjectDef>.AllDefsListForReading
                    .Where(project => project.CanStartNow)
                    .Select(project => project.defName);
                return ToolResult.Refused(ResearchRules.UnknownProject(wanted, startable));
            }
            ResearchSeen seen = ReadProject(research);
            Refusal? cannotStart = ResearchRules.WhyCannotStart(seen);
            if (cannotStart != null)
            {
                return ToolResult.Refused(cannotStart);
            }
            string? projectBefore = Find.ResearchManager.GetProject(research.knowledgeCategory)?.defName;
            if (projectBefore != research.defName)
            {
                Find.ResearchManager.SetCurrentProject(research);
            }
            string? projectAfter = Find.ResearchManager.GetProject(research.knowledgeCategory)?.defName;
            if (projectAfter != research.defName)
            {
                return ToolResult.Refused(new Refusal(
                    RefusalCode.RefusedByGame,
                    "The research manager did not take " + seen.Label + ". The current project is " + (projectAfter ?? "none") + ".",
                    "Check the Research tab.",
                    nothingChanged: projectAfter == projectBefore));
            }
            return ToolResult.Done(ResearchRules.Reply(projectBefore, projectAfter, seen));
        }

        private static ResearchSeen ReadProject(ResearchProjectDef research)
        {
            IEnumerable<ResearchProjectDef> prerequisites = (research.prerequisites ?? new List<ResearchProjectDef>())
                .Concat(research.hiddenPrerequisites ?? new List<ResearchProjectDef>());
            return new ResearchSeen
            {
                DefName = research.defName,
                Label = research.LabelCap,
                Finished = research.IsFinished,
                MissingPrerequisites = prerequisites.Where(prerequisite => !prerequisite.IsFinished).Select(prerequisite => prerequisite.defName).ToList(),
                CanStartNow = research.CanStartNow,
                WhyNotStartable = WhyNotStartable(research),
            };
        }

        private static string WhyNotStartable(ResearchProjectDef research)
        {
            if (!research.TechprintRequirementMet)
            {
                return "it needs " + research.TechprintCount + " techprints applied, " + research.TechprintsApplied + " are applied.";
            }
            if (research.requiredResearchBuilding != null && !research.PlayerHasAnyAppropriateResearchBench)
            {
                return "it needs a " + research.requiredResearchBuilding.label + ".";
            }
            if (research.IsHidden)
            {
                return "it is still hidden.";
            }
            return "a requirement in the Research tab is not met (mechanitor, studied or inspected things).";
        }
    }
}
