using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record ResearchProject(string Label, int Cost)
    {
        public int PercentDone { get; init; }
        public bool Finished { get; init; }
        public bool IsCurrent { get; init; }
        public IReadOnlyList<string> MissingPrerequisites { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> MissingBench { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> OtherLocks { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> UnlocksBuildings { get; init; } = Array.Empty<string>();

        public bool CanStartNow => !Finished && MissingPrerequisites.Count == 0 && MissingBench.Count == 0 && OtherLocks.Count == 0;
    }

    public sealed record ResearchFacts(IReadOnlyList<ResearchProject> Projects, bool HasResearchBench, IReadOnlyList<string> Researchers)
    {
        public double? DaysLeft { get; init; }

        public ResearchProject? Current => Projects.FirstOrDefault(project => project.IsCurrent);
    }

    public abstract record ResearchPick;

    public sealed record ResearchFound(ResearchProject Project) : ResearchPick;

    public sealed record ResearchRefused(string Reason) : ResearchPick;

    public static class ResearchRules
    {
        public const int MostCloseMatches = 3;
        public const int MostMatchesNamed = 5;
        public const int MostBuildingsNamed = 4;

        public static ResearchPick Pick(string asked, IReadOnlyList<ResearchProject> projects)
        {
            List<string> labels = projects.Select(project => project.Label).Distinct().ToList();
            IReadOnlyList<string> matching = NameMatching.Matching(asked, labels);
            if (matching.Count == 0)
                return new ResearchRefused("there is no research project called " + asked + "; the closest are " + string.Join(", ", NameMatching.Closest(asked, labels, MostCloseMatches)));
            List<ResearchProject> found = projects.Where(project => matching.Contains(project.Label)).ToList();
            if (found.Count > 1)
            {
                List<ResearchProject> open = found.Where(project => project.CanStartNow).ToList();
                if (open.Count == 1)
                    return new ResearchFound(open[0]);
                return new ResearchRefused(asked + " matches several research projects: " + string.Join(", ", matching.Take(MostMatchesNamed)) + "; use one whole label");
            }
            ResearchProject project = found[0];
            if (project.Finished)
                return new ResearchRefused(project.Label + " is already finished");
            if (!project.CanStartNow)
                return new ResearchRefused(project.Label + " cannot start yet: it needs " + string.Join("; and ", Needs(project)));
            return new ResearchFound(project);
        }

        public static string Done(ResearchProject project, ResearchFacts facts)
        {
            string done = "current research project is now " + project.Label + ", " + project.PercentDone + "% of " + project.Cost + " done";
            string? stopped = WhyResearchCannotHappen(facts);
            return stopped == null ? done : done + "; but nobody can research yet: " + stopped;
        }

        public static string Section(ResearchFacts? facts)
        {
            if (facts == null)
                return "";
            var text = new StringBuilder();
            text.Append("Research:\n");
            text.Append("  ").Append(CurrentLine(facts)).Append('\n');
            string? stopped = WhyResearchCannotHappen(facts);
            if (stopped != null)
                text.Append("  Research cannot happen now: ").Append(stopped).Append('\n');
            if (facts.Researchers.Count > 0)
                text.Append("  Colonists with Research work: ").Append(string.Join(", ", facts.Researchers)).Append('\n');
            List<ResearchProject> open = facts.Projects
                .Where(project => project.CanStartNow && !project.IsCurrent)
                .OrderBy(project => project.Cost)
                .ThenBy(project => project.Label, StringComparer.Ordinal)
                .ToList();
            text.Append("  Can start now (cost: buildings it unlocks):");
            if (open.Count == 0)
                text.Append(" none");
            text.Append('\n');
            foreach (ResearchProject project in open)
                text.Append("    ").Append(ProjectLine(project)).Append('\n');
            return text.ToString().TrimEnd('\n');
        }

        private static string? WhyResearchCannotHappen(ResearchFacts facts)
        {
            var causes = new List<string>();
            if (!facts.HasResearchBench)
                causes.Add("the colony has no research bench");
            if (facts.Researchers.Count == 0)
                causes.Add("no colonist has Research work turned on");
            return causes.Count == 0 ? null : string.Join(", and ", causes);
        }

        private static string CurrentLine(ResearchFacts facts)
        {
            ResearchProject? current = facts.Current;
            if (current == null)
                return "There is no current project, so nobody researches until I pick one with research.";
            string line = "Current project: " + current.Label + ", " + current.PercentDone + "% of " + current.Cost + " done";
            if (facts.DaysLeft is double days)
                line += ", " + DaysText(days) + " at the pace so far";
            return line + ".";
        }

        private static string DaysText(double days)
        {
            if (days < 1)
                return "less than a day left";
            int whole = (int)Math.Round(days, MidpointRounding.AwayFromZero);
            return "about " + whole + (whole == 1 ? " day" : " days") + " left";
        }

        private static string ProjectLine(ResearchProject project)
        {
            string line = project.Label + " " + project.Cost;
            if (project.UnlocksBuildings.Count == 0)
                return line;
            line += ": " + string.Join(", ", project.UnlocksBuildings.Take(MostBuildingsNamed));
            int more = project.UnlocksBuildings.Count - MostBuildingsNamed;
            return more > 0 ? line + " and " + more + " more" : line;
        }

        private static List<string> Needs(ResearchProject project)
        {
            var needs = new List<string>();
            if (project.MissingPrerequisites.Count > 0)
                needs.Add("research first: " + string.Join(", ", project.MissingPrerequisites));
            if (project.MissingBench.Count > 0)
                needs.Add(string.Join(" with ", project.MissingBench.Select(BuildRules.WithArticle)) + ", which the colony lacks");
            needs.AddRange(project.OtherLocks);
            return needs;
        }
    }
}
