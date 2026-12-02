using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public sealed class RecipeSeen
    {
        public string DefName = "";
        public string Label = "";
    }

    public sealed class BillSeen
    {
        public string Label = "";
        public string Recipe = "";
        public string? RepeatMode;
        public int? Count;
        public bool Suspended;
    }

    public static class BillRepeatModes
    {
        private static readonly (string Name, string DefName)[] Modes =
        {
            ("forever", "Forever"),
            ("count", "RepeatCount"),
            ("untilYouHave", "TargetCount"),
        };

        public static readonly IReadOnlyList<string> Names = Modes.Select(mode => mode.Name).ToList();

        public static string DefName(string name) => Modes.First(mode => mode.Name == name).DefName;

        public static string? NameOf(string defName) => Modes.Where(mode => mode.DefName == defName).Select(mode => mode.Name).FirstOrDefault();
    }

    public static class BillRules
    {
        public static Refusal NoBillGiver(int x, int z, IReadOnlyList<string> thingsOnCell)
        {
            string message = thingsOnCell.Count == 0
                ? "Cell (" + x + ", " + z + ") is empty. No workbench there."
                : "No workbench on (" + x + ", " + z + "). Things there: " + string.Join(", ", thingsOnCell) + ".";
            return new Refusal(RefusalCode.NotFound, message, "Send any cell the workbench covers. find_things kind building lists buildings and their cells.");
        }

        public static RecipeSeen? MatchRecipe(IEnumerable<RecipeSeen> offered, string wanted)
        {
            return offered.FirstOrDefault(recipe => PawnNames.SameText(recipe.DefName, wanted) || PawnNames.SameText(recipe.Label, wanted));
        }

        public static Refusal UnknownRecipe(string building, string wanted, IEnumerable<RecipeSeen> offered)
        {
            return new Refusal(
                RefusalCode.NotInList,
                building + " has no recipe \"" + wanted + "\" now.",
                "It offers: " + string.Join(", ", offered.Select(recipe => recipe.Label + " (" + recipe.DefName + ")")) + ".");
        }

        public static Refusal? CheckCount(string repeatMode, double? count)
        {
            if (repeatMode == "forever")
            {
                return null;
            }
            if (!count.HasValue)
            {
                return new Refusal(RefusalCode.MissingArgument, "repeatMode " + repeatMode + " needs `count`.", "Send `count` as a whole number of 1 or more.");
            }
            if (Math.Floor(count.Value) != count.Value)
            {
                return new Refusal(RefusalCode.WrongType, "`count` is " + count.Value + ", not a whole number.", "Send `count` as a whole number of 1 or more.");
            }
            return null;
        }

        public static Refusal? StackFull(string building, int billCount, int maxBills)
        {
            if (billCount < maxBills)
            {
                return null;
            }
            return new Refusal(RefusalCode.NotNow, building + " already has " + billCount + " bills, the most the game allows.", "Remove a bill in the game first.");
        }

        public static Json ListReply(string building, string buildingId, IEnumerable<BillSeen> bills, IEnumerable<RecipeSeen> recipes)
        {
            return Json.Object(
                ("building", building),
                ("buildingId", buildingId),
                ("bills", Json.List(bills.Select(BillJson))),
                ("recipes", Json.List(recipes.Select(recipe => Json.Object(("defName", recipe.DefName), ("label", recipe.Label))))));
        }

        public static Json AddReply(string building, string buildingId, BillSeen added, IEnumerable<BillSeen> before, IEnumerable<BillSeen> after, string message)
        {
            return Json.Object(
                ("changed", true),
                ("building", building),
                ("buildingId", buildingId),
                ("bill", BillJson(added)),
                ("message", message),
                ("before", Json.Object(("bills", Json.List(before.Select(BillJson))))),
                ("after", Json.Object(("bills", Json.List(after.Select(BillJson))))));
        }

        private static Json BillJson(BillSeen bill)
        {
            return Json.Object(
                ("label", bill.Label),
                ("recipe", bill.Recipe),
                ("repeatMode", bill.RepeatMode),
                ("count", bill.Count),
                ("suspended", bill.Suspended));
        }
    }
}
