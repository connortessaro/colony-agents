using System;
using System.Collections.Generic;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record FireCell(int X, int Z);

    public sealed record ColonistTroubleFacts(int Id, string Name)
    {
        public bool Downed { get; init; }
        public bool Starving { get; init; }
        public string MentalBreak { get; init; } = "";
        public double Mood { get; init; } = 1;
        public double MinorBreakThreshold { get; init; }
    }

    public sealed record TroubleFacts(int Hostiles, IReadOnlyList<ColonistTroubleFacts> Colonists)
    {
        public IReadOnlyList<FireCell> HomeFires { get; init; } = Array.Empty<FireCell>();
        public IReadOnlyList<GameConditionReading> Conditions { get; init; } = Array.Empty<GameConditionReading>();
    }

    public static class TroubleRules
    {
        public const double NearBreakMargin = 0.05;
        public const double NearBreakEndsMargin = 0.10;

        public static IReadOnlyList<Trouble> Find(TroubleFacts facts)
        {
            var troubles = new List<Trouble>();
            if (facts.Hostiles > 0)
                troubles.Add(new Trouble("raid", facts.Hostiles + " hostile(s) on the home map"));
            if (facts.HomeFires.Count > 0)
                troubles.Add(new Trouble("fire", FireCause(facts.HomeFires)));
            foreach (GameConditionReading condition in facts.Conditions)
            {
                if (!condition.Good)
                    troubles.Add(new Trouble("condition:" + condition.DefName, GameConditionText.Cause(condition)));
            }
            foreach (ColonistTroubleFacts colonist in facts.Colonists)
                AddColonistTroubles(troubles, colonist);
            return troubles;
        }

        private static string FireCause(IReadOnlyList<FireCell> fires)
        {
            FireCell first = fires[0];
            string cause = "fire in the home area at (" + first.X + "," + first.Z + ")";
            int others = fires.Count - 1;
            if (others == 0)
                return cause;
            return cause + " and " + others + (others == 1 ? " more burning cell" : " more burning cells");
        }

        private static void AddColonistTroubles(List<Trouble> troubles, ColonistTroubleFacts colonist)
        {
            if (colonist.Downed)
                troubles.Add(new Trouble("downed:" + colonist.Id, colonist.Name + " is downed"));
            if (colonist.Starving)
                troubles.Add(new Trouble("starving:" + colonist.Id, colonist.Name + " is starving"));
            if (colonist.MentalBreak.Length > 0)
                troubles.Add(new Trouble("mental break:" + colonist.Id, colonist.Name + " has a mental break: " + colonist.MentalBreak));
            double gap = colonist.Mood - colonist.MinorBreakThreshold;
            if (gap < NearBreakEndsMargin)
                troubles.Add(new Trouble("near break:" + colonist.Id, NearBreakCause(colonist, gap), CanBegin: gap < NearBreakMargin));
        }

        private static string NearBreakCause(ColonistTroubleFacts colonist, double gap)
        {
            string where = gap < 0 ? " is below " : " is close to ";
            return colonist.Name + "'s mood " + Percent(colonist.Mood) + where + "the mental break threshold " + Percent(colonist.MinorBreakThreshold);
        }

        private static string Percent(double fraction)
        {
            return (int)Math.Round(fraction * 100, MidpointRounding.AwayFromZero) + "%";
        }

        public static string Section(IReadOnlyList<Trouble> troubles)
        {
            if (troubles.Count == 0)
                return "Urgent now: nothing\n";
            var text = new StringBuilder("Urgent now:\n");
            foreach (Trouble trouble in troubles)
                text.Append("  ").Append(trouble.Cause).Append('\n');
            return text.ToString();
        }
    }
}
