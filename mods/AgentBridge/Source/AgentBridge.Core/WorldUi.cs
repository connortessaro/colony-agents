using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public static class WorldUiRules
    {
        public static Json DesignatorListReply(IEnumerable<(string Category, string Label, bool Visible)> designators)
        {
            var byCategory = designators
                .GroupBy(entry => entry.Category)
                .Select(group => Json.Object(
                    ("category", Json.Text(group.Key)),
                    ("designators", Json.TextList(group.Select(entry => entry.Label)))))
                .ToList();
            return Json.Object(("categories", Json.List(byCategory)));
        }

        public static Json DesignateReply(string designator, int accepted, int applied, IEnumerable<string> rejected)
        {
            var rejectedList = rejected.ToList();
            var facts = new List<(string, Json)>
            {
                ("changed", Json.Bool(accepted > 0)),
                ("designator", Json.Text(designator)),
                ("acceptedCells", Json.Number(accepted)),
                ("appliedCells", Json.Number(applied)),
            };
            if (rejectedList.Count > 0)
            {
                facts.Add(("rejectedCells", Json.TextList(rejectedList)));
            }
            facts.Add(("message", Json.Text(designator + " applied to " + accepted + " cells.")));
            return Json.Object(facts.ToArray());
        }

        public static Json AlertsReply(IEnumerable<(string Label, string Priority, string? Explanation)> alerts)
        {
            var list = alerts
                .Select(alert => Json.Object(
                    ("label", Json.Text(alert.Label)),
                    ("priority", Json.Text(alert.Priority)),
                    ("explanation", Json.Text(alert.Explanation))))
                .ToList();
            return Json.Object(("alerts", Json.List(list)));
        }

        public static Json LettersReply(IEnumerable<(int Index, string Label, string Def, bool Dismissible)> letters)
        {
            var list = letters
                .Select(letter => Json.Object(
                    ("index", Json.Number(letter.Index)),
                    ("label", Json.Text(letter.Label)),
                    ("def", Json.Text(letter.Def)),
                    ("dismissible", Json.Bool(letter.Dismissible))))
                .ToList();
            return Json.Object(("letters", Json.List(list)));
        }

        public static Json DismissReply(string label)
        {
            return Json.Object(
                ("changed", Json.Bool(true)),
                ("message", Json.Text("Removed the letter " + label + ".")));
        }
    }
}
