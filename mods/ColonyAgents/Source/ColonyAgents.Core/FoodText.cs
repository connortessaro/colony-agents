using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record FoodEaters(int Colonists, int Prisoners, int Animals);

    public static class FoodText
    {
        public static string Line(double nutrition, double forbiddenNutrition, double nutritionPerDay, FoodEaters eaters)
        {
            string forWhom = " for " + EatersText(eaters);
            string forbidden = forbiddenNutrition > 0 && nutritionPerDay > 0
                ? ", plus " + DaysText(forbiddenNutrition / nutritionPerDay) + " in forbidden food that colonists eat only after unforbid"
                : "";
            if (nutrition <= 0)
                return "Food: none left" + forWhom + forbidden;
            if (nutritionPerDay <= 0)
                return "Food: nobody is eating it";
            return "Food: " + DaysText(nutrition / nutritionPerDay) + " left" + forWhom + forbidden;
        }

        private static string DaysText(double days)
        {
            if (days < 1)
                return "less than 1 day";
            return "about " + (int)Math.Floor(days) + (days < 2 ? " day" : " days");
        }

        private static string EatersText(FoodEaters eaters)
        {
            var groups = new List<string> { Counted(eaters.Colonists, "colonist", "colonists") };
            if (eaters.Prisoners > 0)
                groups.Add(Counted(eaters.Prisoners, "prisoner", "prisoners"));
            if (eaters.Animals > 0)
                groups.Add(Counted(eaters.Animals, "animal", "animals"));
            string text = groups.Count == 1 ? groups[0] : string.Join(", ", groups.Take(groups.Count - 1)) + " and " + groups[groups.Count - 1];
            if (eaters.Animals > 0)
                text += " (animals that graze are not counted)";
            return text;
        }

        private static string Counted(int count, string one, string many)
        {
            return count + " " + (count == 1 ? one : many);
        }
    }
}
