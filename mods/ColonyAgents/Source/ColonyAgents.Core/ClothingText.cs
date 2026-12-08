using System;
using System.Collections.Generic;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record ColonistClothes(string Name, string? Policy, IReadOnlyList<string> Worn, double ComfortMinCelsius, double ComfortMaxCelsius);

    public sealed record ClothingFacts(IReadOnlyList<string> Policies, IReadOnlyList<ColonistClothes> Colonists);

    public static class ClothingText
    {
        public static string Section(ClothingFacts? facts)
        {
            if (facts == null)
                return "";
            var text = new StringBuilder();
            text.Append("Clothing (apparel policies: ").Append(string.Join(", ", facts.Policies)).Append("):");
            foreach (ColonistClothes colonist in facts.Colonists)
            {
                text.Append("\n  ").Append(colonist.Name)
                    .Append(colonist.Policy == null ? " follows no policy" : " follows " + colonist.Policy)
                    .Append(", wears ").Append(colonist.Worn.Count == 0 ? "nothing" : string.Join(", ", colonist.Worn))
                    .Append("; comfortable from ").Append(Whole(colonist.ComfortMinCelsius)).Append(" to ").Append(Whole(colonist.ComfortMaxCelsius)).Append(" C");
            }
            return text.ToString();
        }

        private static int Whole(double celsius)
        {
            return (int)Math.Round(celsius, MidpointRounding.AwayFromZero);
        }
    }
}
