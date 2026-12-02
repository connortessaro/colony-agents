using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public sealed class ResearchSeen
    {
        public string DefName = "";
        public string Label = "";
        public bool Finished;
        public List<string> MissingPrerequisites = new List<string>();
        public bool CanStartNow;
        public string WhyNotStartable = "";
    }

    public static class ResearchRules
    {
        public static bool Matches(string wanted, string defName, string? label)
        {
            return PawnNames.SameText(defName, wanted) || PawnNames.SameText(label, wanted);
        }

        public static Refusal UnknownProject(string wanted, IEnumerable<string> startableNow)
        {
            return new Refusal(
                RefusalCode.NotInList,
                "No research project is named " + wanted + ".",
                "Projects that can start now: " + string.Join(", ", startableNow) + ".");
        }

        public static Refusal? WhyCannotStart(ResearchSeen project)
        {
            if (project.Finished)
            {
                return new Refusal(RefusalCode.NotNow, project.Label + " is already finished.", "Pick a project that is not finished.");
            }
            if (project.MissingPrerequisites.Count > 0)
            {
                return new Refusal(
                    RefusalCode.NotNow,
                    project.Label + " needs these projects finished first: " + string.Join(", ", project.MissingPrerequisites) + ".",
                    "Research " + project.MissingPrerequisites[0] + " first.");
            }
            if (!project.CanStartNow)
            {
                return new Refusal(RefusalCode.NotNow, project.Label + " cannot start now: " + project.WhyNotStartable, "Check the Research tab for what is missing.");
            }
            return null;
        }

        public static Json Reply(string? projectBefore, string? projectAfter, ResearchSeen chosen)
        {
            bool changed = projectBefore != projectAfter;
            return Json.Object(
                ("changed", changed),
                ("project", chosen.DefName),
                ("label", chosen.Label),
                ("message", changed ? "Now researching " + chosen.Label + "." : chosen.Label + " was already the current project."),
                ("before", Json.Object(("project", projectBefore))),
                ("after", Json.Object(("project", projectAfter))));
        }
    }
}
