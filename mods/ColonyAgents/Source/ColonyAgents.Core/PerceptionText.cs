using System.Text;

namespace ColonyAgents.Core
{
    public static class PerceptionText
    {
        public static string Format(ColonistFacts facts)
        {
            var text = new StringBuilder();
            text.AppendLine("You are " + facts.Name + ", age " + facts.Age + ", standing at cell (" + facts.CellX + "," + facts.CellZ + ").");
            text.AppendLine("You are now: " + facts.CurrentJob);
            text.AppendLine("Needs:");
            foreach (NeedReading need in facts.Needs)
                text.AppendLine("  " + need.Label + " " + need.Percent + "%");
            return text.ToString();
        }
    }
}
