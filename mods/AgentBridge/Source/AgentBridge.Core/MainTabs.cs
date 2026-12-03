using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public sealed class MainTabSeen
    {
        public string Id = "";
        public string Label = "";
        public int Order;
        public bool Open;
        public bool Minimized;
        public bool Visible;
        public bool Disabled;
        public string HotKey = "";
    }

    public static class MainTabsRules
    {
        public static bool Matches(string wanted, string defName, string? label)
        {
            return PawnNames.SameText(defName, wanted) || PawnNames.SameText(label, wanted);
        }

        public static Refusal UnknownTab(string wanted, IEnumerable<string> ids)
        {
            return new Refusal(
                RefusalCode.NotInList,
                "No bottom-bar button is named " + wanted + ".",
                "Buttons: " + string.Join(", ", ids) + ".");
        }

        public static Refusal DisabledButton(string label)
        {
            return new Refusal(
                RefusalCode.NotNow,
                "The " + label + " button is greyed out right now.",
                "The game disables a button in some states; call the list again later.");
        }

        public static Json ListReply(string? openId, IEnumerable<MainTabSeen> tabs)
        {
            return Json.Object(
                ("openTab", Json.Text(openId)),
                ("tabs", Json.List(tabs.Select(One))));
        }

        public static Json ClickReply(MainTabSeen clicked, string? openBefore, string? openAfter)
        {
            bool changed = openBefore != openAfter;
            return Json.Object(
                ("changed", Json.Bool(changed)),
                ("clicked", Json.Text(clicked.Id)),
                ("label", Json.Text(clicked.Label)),
                ("message", Json.Text(Message(clicked, changed, openAfter))),
                ("before", Json.Object(("openTab", Json.Text(openBefore)))),
                ("after", Json.Object(("openTab", Json.Text(openAfter)))));
        }

        private static Json One(MainTabSeen tab)
        {
            return Json.Object(
                ("id", Json.Text(tab.Id)),
                ("label", Json.Text(tab.Label)),
                ("order", Json.Number(tab.Order)),
                ("open", Json.Bool(tab.Open)),
                ("minimized", Json.Bool(tab.Minimized)),
                ("visible", Json.Bool(tab.Visible)),
                ("disabled", Json.Bool(tab.Disabled)),
                ("hotKey", Json.Text(tab.HotKey)));
        }

        private static string Message(MainTabSeen clicked, bool changed, string? openAfter)
        {
            if (!changed)
            {
                return clicked.Label + " was already the open tab; the click closed it or nothing changed.";
            }
            return "Clicked " + clicked.Label + ". The open tab is now " + (openAfter ?? "none") + ".";
        }
    }
}
